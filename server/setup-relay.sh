#!/bin/bash
# Puck relay for Ubuntu. Run as root:  bash setup-relay.sh   (or list the only game server IPs to allow)
set -e
[ $# -ge 1 ] || set -- '*'   # default: any public game server
apt-get update -qq && apt-get install -y -qq caddy python3 curl
IP=$(curl -4 -s https://api.ipify.org)
HOST="${IP//./-}.sslip.io"

cat > /opt/puckrelay.py <<'PY'
import asyncio, ipaddress, json, os

ALLOWED = set(os.environ.get("ALLOWED", "*").split())  # game server IPs, or * for any public one
PORTS = range(10400, 10500)
MAX_PLAYERS = 40         # player IPs registered at once
MAX_PER_PLAYER = 5       # game servers one player IP can be registered for
MAX_SOCKETS = 3          # game connections per player on one port
MAX_PACKETS = 1000       # per second, per connection
PINGS_PER_MINUTE = 20    # ping requests per player
ping_log = {}            # player IP -> times of recent ping requests
IDLE = 600               # seconds before an unused registration is dropped
ports = {}               # (game ip, game port) -> Front

def now():
    return asyncio.get_running_loop().time()

class Upstream(asyncio.DatagramProtocol):      # game server -> player
    def __init__(self, front, client):
        self.front, self.client = front, client
    def datagram_received(self, data, addr):
        self.front.transport.sendto(data, self.client)

class Front(asyncio.DatagramProtocol):         # player -> game server
    def __init__(self, target):
        self.target = target
        self.players = {}    # player IP -> last time seen
        self.links = {}      # player (ip, port) -> task, window start, count, last used
    def connection_made(self, transport):
        self.transport, self.port = transport, transport.get_extra_info("sockname")[1]
    def datagram_received(self, data, addr):
        if addr[0] not in self.players:        # only players who registered
            return
        link = self.links.get(addr)
        if link is None:
            # Every join uses a new port, so close this player's oldest connection to make room.
            mine = [a for a in self.links if a[0] == addr[0]]
            if len(mine) >= MAX_SOCKETS:
                self.close(min(mine, key=lambda a: self.links[a][3]))
            task = asyncio.ensure_future(asyncio.get_running_loop().create_datagram_endpoint(
                lambda: Upstream(self, addr), remote_addr=self.target))
            link = self.links[addr] = [task, now(), 0, now()]
        self.players[addr[0]] = link[3] = now()
        if now() - link[1] >= 1:
            link[1], link[2] = now(), 0
        link[2] += 1
        if link[2] > MAX_PACKETS:
            return
        if link[0].done():
            link[0].result()[0].sendto(data)
        else:
            link[0].add_done_callback(lambda t: t.result()[0].sendto(data))
    def drop(self, ip):
        self.players.pop(ip, None)
        for a in [a for a in self.links if a[0] == ip]:
            self.close(a)
    def close(self, addr):
        task = self.links.pop(addr)[0]
        task.add_done_callback(lambda t: t.result()[0].close())

def expire():
    for target, front in list(ports.items()):
        for ip, seen in list(front.players.items()):
            if now() - seen > IDLE:
                front.drop(ip)
        if not front.players:
            front.transport.close()
            del ports[target]

async def register(player, target):
    expire()
    mine = [f for f in ports.values() if player in f.players]
    everyone = {ip for f in ports.values() for ip in f.players}
    if player not in everyone and len(everyone) >= MAX_PLAYERS:
        raise PermissionError("relay full")
    if target not in ports:
        used = {f.port for f in ports.values()}
        port = next(p for p in PORTS if p not in used)
        _, front = await asyncio.get_running_loop().create_datagram_endpoint(
            lambda: Front(target), local_addr=("0.0.0.0", port))
        ports[target] = front
    front = ports[target]
    if front not in mine and len(mine) >= MAX_PER_PLAYER:
        min(mine, key=lambda f: f.players[player]).drop(player)
    front.players[player] = now()
    return front.port

def may_ping(player):
    for ip, times in list(ping_log.items()):
        ping_log[ip] = [t for t in times if now() - t < 60]
        if not ping_log[ip]:
            del ping_log[ip]
    times = ping_log.setdefault(player, [])
    if len(times) >= PINGS_PER_MINUTE:
        return False
    times.append(now())
    return True

async def measure(target):
    """Average time in ms to open a TCP connection to the game server, or -1."""
    samples = []
    for i in range(12):                        # spread over about 3 seconds
        if i:
            await asyncio.sleep(0.25)
        start = now()
        try:
            _, writer = await asyncio.wait_for(asyncio.open_connection(*target), 1)
        except (OSError, asyncio.TimeoutError):
            continue
        samples.append((now() - start) * 1000)
        writer.close()
    return round(sum(samples) / len(samples)) if samples else -1

async def handle(reader, writer):
    status, reply = "403 Forbidden", {}
    try:
        head = (await asyncio.wait_for(reader.readuntil(b"\r\n\r\n"), 5)).decode()
        lines = head.split("\r\n")
        headers = {k.lower(): v.strip() for k, v in (l.split(":", 1) for l in lines[1:] if ":" in l)}
        if lines[0].startswith(("POST /register ", "POST /ping ")):
            if headers.get("expect", "").lower() == "100-continue":
                writer.write(b"HTTP/1.1 100 Continue\r\n\r\n")
            size = int(headers["content-length"])
            if size > 200:
                raise ValueError("body too large")
            req = json.loads(await asyncio.wait_for(reader.readexactly(size), 5))
            ip, port = str(ipaddress.IPv4Address(req["target_ip"])), int(req["target_port"])
            # Caddy sets this to the player's real address.
            player = headers["x-forwarded-for"].split(",")[-1].strip()
            public = ipaddress.ip_address(ip).is_global and not ipaddress.ip_address(ip).is_multicast
            # Ports under 1024 are never game servers.
            if public and ("*" in ALLOWED or ip in ALLOWED) and 1024 <= port < 65536:
                if lines[0].startswith("POST /register "):
                    status, reply = "200 OK", {"external_port": await register(player, (ip, port))}
                elif may_ping(player):
                    status, reply = "200 OK", {"ms": await measure((ip, port))}
                else:
                    status = "429 Too Many Requests"
    except Exception as e:
        status = "400 Bad Request"
        print("refused:", e, flush=True)
    out = json.dumps(reply).encode()
    writer.write(f"HTTP/1.1 {status}\r\nContent-Type: application/json\r\nContent-Length: {len(out)}\r\nConnection: close\r\n\r\n".encode() + out)
    await writer.drain()
    writer.close()

async def main():
    server = await asyncio.start_server(handle, "127.0.0.1", 8080)
    async with server:
        while True:
            await asyncio.sleep(60)
            expire()

if __name__ == "__main__":
    asyncio.run(main())
PY

cat > /etc/systemd/system/puckrelay.service <<UNIT
[Unit]
Description=Puck relay
After=network-online.target
[Service]
Environment="ALLOWED=$*"
ExecStart=/usr/bin/python3 /opt/puckrelay.py
Restart=always
DynamicUser=yes
[Install]
WantedBy=multi-user.target
UNIT

printf '%s {\n    reverse_proxy 127.0.0.1:8080\n}\n' "$HOST" > /etc/caddy/Caddyfile
systemctl daemon-reload
systemctl enable --now puckrelay caddy
systemctl restart puckrelay caddy
if command -v ufw >/dev/null; then ufw allow 80/tcp; ufw allow 443/tcp; ufw allow 10400:10499/udp; fi

echo; echo "Relay running."; echo "Host: $HOST"; echo "IP:   $IP"
