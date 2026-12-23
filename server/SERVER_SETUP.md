# Puck Relay: setting up a new server

Replace `SERVER_IP` with the new server's public IP address.

## 1. Create the server

On the Linode or Vultr (or any provider) website:

- Shared CPU, smallest plan, latest Ubuntu LTS, public IPv4
- A long, unique root password
- If you use a cloud firewall, allow TCP 22, 80, 443 and UDP 10400–10499

## 2. Copy the script

In PowerShell on your PC, inside `puck-relay\server`. **Keep the colon at the end.**

```powershell
scp setup-relay.sh root@SERVER_IP:
```

## 3. Log in

Type `yes` if asked, then the root password (it stays invisible).

```powershell
ssh root@SERVER_IP
```

## 4. Install the relay

On the server:

```bash
bash setup-relay.sh
```

To allow only certain game servers instead of any:

```bash
bash setup-relay.sh GAME_SERVER_IP ANOTHER_GAME_SERVER_IP
```

Only if you see `\r` errors, run this and then the install again:

```bash
sed -i 's/\r$//' setup-relay.sh
```

Write down the **Host** and **IP** it prints.

## 5. Check it

Both should say `active`. Then leave the server.

```bash
systemctl is-active puckrelay caddy
exit
```

## 6. Add it to the menu

On GitHub, edit `mod/relays.txt`, add one line in the form `Name|Host|IP` and commit. For example:

```text
Vultr Chicago|99-888-777-666.sslip.io|99.888.777.666
```

Restart Puck, press **F7** and check that the new relay appears.

## Upkeep

Log in with `ssh` first.

| Task | Command |
|---|---|
| Update the server | `apt update && apt upgrade` |
| Restart the relay | `systemctl restart puckrelay` |
| Stop the relay | `systemctl stop puckrelay` |
| View recent messages | `journalctl -u puckrelay -n 30 --no-pager` |
| Change the root password | `passwd` |

To stop paying, **delete** the server on the provider's website and remove its line from `relays.txt`. Powering it off is not enough.
