using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Threading;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UIElements;

public class RelayPatchedPlugin : IPuckPlugin
{
    static readonly Harmony harmony = new Harmony("relay.patched");
    static GameObject menu;

    public bool OnEnable()
    {
        try
        {
            harmony.PatchAll();
            Relays.Refresh();
            menu = new GameObject("RelayMenu");
            UnityEngine.Object.DontDestroyOnLoad(menu);
            menu.AddComponent<RelayMenu>();
            Debug.Log("[RelayPatched] Enabled.");
            return true;
        }
        catch (Exception e) { Debug.Log("[RelayPatched] Patch failed: " + e); return false; }
    }

    public bool OnDisable()
    {
        harmony.UnpatchSelf();
        if (menu != null) UnityEngine.Object.Destroy(menu);
        return true;
    }
}

class Relay { public string Name, Host, Ip; }

static class Relays
{
    // The public list players download.
    const string ListUrl = "https://raw.githubusercontent.com/balsimransingh/puck-relay/main/mod/relays.txt";

    // Starts with the copy built into the DLL, then Refresh replaces it with GitHub's.
    public static volatile List<Relay> All = Parse(new StreamReader(typeof(Relays).Assembly.GetManifestResourceStream("relays.txt")).ReadToEnd());

    static List<Relay> Parse(string text)
    {
        var list = new List<Relay>();
        foreach (string line in text.Split('\n'))
        {
            string[] p = line.Trim().Split('|');
            IPAddress ip;
            if (!line.StartsWith("#") && p.Length == 3 && Uri.CheckHostName(p[1]) != UriHostNameType.Unknown && IPAddress.TryParse(p[2], out ip))
                list.Add(new Relay { Name = p[0], Host = p[1], Ip = p[2] });
        }
        return list;
    }

    // Runs in the background so the game doesn't pause.
    public static void Refresh()
    {
        ThreadPool.QueueUserWorkItem(delegate
        {
            try
            {
                var request = (HttpWebRequest)WebRequest.Create(ListUrl);
                request.Timeout = 5000;
                using (var r = new StreamReader(request.GetResponse().GetResponseStream()))
                {
                    var list = Parse(r.ReadToEnd());
                    if (list.Count > 0) { All = list; Debug.Log("[RelayPatched] Loaded " + list.Count + " relay(s) from GitHub."); }
                }
            }
            catch (Exception e) { Debug.Log("[RelayPatched] Using built-in relay list: " + e.Message); }
        });
    }

    // Only the chosen name is saved: <game folder>/PuckRelay/selected.txt
    static string ChoiceFile
    {
        get { return Path.Combine(Path.Combine(Path.GetDirectoryName(Application.dataPath), "PuckRelay"), "selected.txt"); }
    }

    // Null means connect directly.
    public static Relay Current
    {
        get
        {
            try { string name = File.ReadAllText(ChoiceFile).Trim(); return All.Find(x => x.Name == name); }
            catch (Exception) { return null; }
        }
    }

    public static void Choose(string name)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ChoiceFile));
        File.WriteAllText(ChoiceFile, name);
    }
}

// The route in use, and the last ping seen on each route this session.
static class Session
{
    public static string Route;
    public static int Live;   // ms, 0 when not connected
    public static readonly Dictionary<string, int> LastPing = new Dictionary<string, int>();

    // Reads the ping Puck keeps on your own player, so it matches what the game shows.
    public static void Sample()
    {
        Live = 0;
        if (Route == null) return;
        try
        {
            foreach (Player player in UnityEngine.Object.FindObjectsOfType<Player>())
                if (player.IsOwner) Live = (int)player.Ping;
            if (Live > 0) LastPing[Route] = Live;
        }
        catch (Exception e) { Route = null; Debug.Log("[RelayPatched] Could not read ping: " + e.Message); }
    }
}

public class RelayMenu : MonoBehaviour
{
    const float Width = 250, Row = 28, Gap = 4;

    readonly List<VisualElement> blocked = new List<VisualElement>();
    AudioSource audioSource;
    int lastSample;
    AudioClip hoverSound, clickSound;
    string hovered;

    bool open;
    string current = "Direct", error = "";

    Texture2D panel, accent, idle, hover, chosen;
    GUIStyle title, hint, nameText, badge, footer, idleButton, chosenButton;

    static Font font;

    static Color Rgb(int r, int g, int b) { return new Color(r / 255f, g / 255f, b / 255f, 1f); }

    static Texture2D Solid(Color color)
    {
        var texture = new Texture2D(1, 1);
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return texture;
    }

    static GUIStyle Text(int size, Color color, TextAnchor anchor, FontStyle weight)
    {
        var style = new GUIStyle();
        style.font = font;
        style.fontSize = size;
        style.fontStyle = weight;
        style.alignment = anchor;
        style.wordWrap = true;
        style.normal.textColor = color;
        return style;
    }

    static GUIStyle Fill(Texture2D normal, Texture2D over)
    {
        var style = new GUIStyle();
        style.normal.background = normal;
        style.hover.background = over;
        style.active.background = over;
        return style;
    }

    void BuildStyles()
    {
        // Uses the first of these that Windows has installed.
        font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial" }, 13);

        panel = Solid(Rgb(17, 22, 31));
        accent = Solid(Rgb(79, 195, 247));
        idle = Solid(Rgb(31, 39, 53));
        hover = Solid(Rgb(45, 57, 76));
        chosen = Solid(Rgb(29, 62, 88));

        Color white = Rgb(236, 242, 248), grey = Rgb(138, 152, 171), blue = Rgb(79, 195, 247);
        title = Text(14, white, TextAnchor.MiddleLeft, FontStyle.Bold);
        hint = Text(10, grey, TextAnchor.MiddleRight, FontStyle.Normal);
        nameText = Text(13, white, TextAnchor.MiddleLeft, FontStyle.Normal);
        badge = Text(11, blue, TextAnchor.MiddleRight, FontStyle.Bold);
        footer = Text(10, grey, TextAnchor.MiddleCenter, FontStyle.Normal);
        idleButton = Fill(idle, hover);
        chosenButton = Fill(chosen, chosen);
    }

    void OnGUI()
    {
        Event ev = Event.current;
        if (ev.type == EventType.KeyDown && ev.keyCode == KeyCode.F7)
        {
            open = !open;
            Relay r = Relays.Current;
            current = r == null ? "Direct" : r.Name;
            if (open) { BlockGameUI(); }
            else UnblockGameUI();
        }
        if (!open) return;

        // The game can unload textures between scenes, so rebuild them if needed.
        if (panel == null) BuildStyles();

        var relays = Relays.All;
        float height = 40 + (Row + Gap) * (relays.Count + 1) + 28;
        float x = (Screen.width - Width) / 2f, y = 70;

        GUI.DrawTexture(new Rect(x, y, Width, height), panel);
        GUI.DrawTexture(new Rect(x, y, Width, 2), accent);
        GUI.Label(new Rect(x + 12, y + 8, 140, 24), "PUCK RELAY", title);
        GUI.Label(new Rect(x + Width - 112, y + 8, 100, 24), "F7 to close", hint);

        string over = null;
        float rowY = y + 38;
        Option(x, rowY, "Direct", ref over);
        foreach (Relay r in relays)
        {
            rowY += Row + Gap;
            Option(x, rowY, r.Name, ref over);
        }
        GUI.Label(new Rect(x + 8, rowY + Row + 4, Width - 16, 24), error == "" ? "In-game ping. Changes apply on next join" : error, footer);

        // Play the hover sound once each time the mouse moves onto a new row.
        if (Event.current.type == EventType.Repaint && over != hovered)
        {
            hovered = over;
            if (over != null) Play(hoverSound, 0.12f);
        }
    }

    void Option(float x, float y, string name, ref string over)
    {
        bool selected = name == current;
        var row = new Rect(x + 8, y, Width - 16, Row);
        if (row.Contains(Event.current.mousePosition)) over = name;
        if (GUI.Button(row, "", selected ? chosenButton : idleButton)) { Play(clickSound, 0.25f); Pick(name); }
        if (selected) GUI.DrawTexture(new Rect(x + 8, y, 3, Row), accent);
        GUI.Label(new Rect(x + 20, y, Width - 90, Row), name, nameText);
        GUI.Label(new Rect(x + Width - 74, y, 58, Row), PingText(name), badge);
    }

    string PingText(string name)
    {
        if (name == Session.Route && Session.Live > 0) return Session.Live + " ms";
        int ms;
        return Session.LastPing.TryGetValue(name, out ms) ? "last " + ms : "--";
    }

    void Update()
    {
        if (Environment.TickCount - lastSample < 1000) return;
        lastSample = Environment.TickCount;
        Session.Sample();
    }

    // Disables the game's own menus so clicks can't go through to them.
    void BlockGameUI()
    {
        try
        {
            foreach (UIDocument document in UnityEngine.Object.FindObjectsOfType<UIDocument>())
            {
                VisualElement root = document.rootVisualElement;
                if (root == null || !root.enabledSelf) continue;
                root.SetEnabled(false);
                blocked.Add(root);
            }
        }
        catch (Exception e) { Debug.Log("[RelayPatched] RelayMenu could not block game UI: " + e.Message); }
    }

    void UnblockGameUI()
    {
        foreach (VisualElement root in blocked) root.SetEnabled(true);
        blocked.Clear();
    }

    void OnDestroy() { UnblockGameUI(); }

    void Start()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        hoverSound = Tone(520f, 0.05f);
        clickSound = Tone(760f, 0.09f);
    }

    // A short, soft tone that fades out, generated here so no sound files are needed.
    static AudioClip Tone(float frequency, float seconds)
    {
        const int rate = 44100;
        var data = new float[(int)(rate * seconds)];
        for (int i = 0; i < data.Length; i++)
        {
            double fade = Math.Min(1.0, i / 200.0) * Math.Pow(1.0 - (double)i / data.Length, 2);
            data[i] = (float)(Math.Sin(2 * Math.PI * frequency * i / rate) * fade);
        }
        var clip = AudioClip.Create("relayTone", data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    void Play(AudioClip clip, float volume)
    {
        try { audioSource.PlayOneShot(clip, volume); }
        catch (Exception e) { Debug.Log("[RelayPatched] RelayMenu sound failed: " + e.Message); }
    }

    void Pick(string name)
    {
        try { Relays.Choose(name); current = name; error = ""; }
        catch (Exception e) { error = e.Message; }
    }
}

// Redirect at the transport, after the game has its join ticket for the real address.
[HarmonyPatch(typeof(Unity.Netcode.Transports.UTP.UnityTransport), "SetConnectionData", new[] { typeof(string), typeof(ushort), typeof(string) })]
static class RedirectPatch
{
    static void Prefix(ref string __0, ref ushort __1)
    {
        try
        {
            // Leave local and practice games alone.
            if (__0.StartsWith("127.") || __0.StartsWith("0.") || __0.StartsWith("10.") || __0.StartsWith("192.168.")) return;

            Session.Route = "Direct";
            Relay relay = Relays.Current;
            if (relay == null) return;

            var request = (HttpWebRequest)WebRequest.Create("https://" + relay.Host + "/register");
            request.Method = "POST";
            request.ContentType = "application/json";
            request.Timeout = 5000;
            using (var w = new StreamWriter(request.GetRequestStream()))
                w.Write("{\"target_ip\":\"" + __0 + "\",\"target_port\":" + __1 + "}");

            string reply;
            using (var r = new StreamReader(request.GetResponse().GetResponseStream()))
                reply = r.ReadToEnd();

            var match = Regex.Match(reply, "\"external_port\"\\s*:\\s*(\\d+)");
            ushort external;
            if (!match.Success || !ushort.TryParse(match.Groups[1].Value, out external) || external == 0)
            {
                Debug.Log("[RelayPatched] Unexpected reply, connecting directly: " + reply);
                return;
            }

            Debug.Log("[RelayPatched] " + __0 + ":" + __1 + " -> " + relay.Ip + ":" + external);
            __0 = relay.Ip;
            __1 = external;
            Session.Route = relay.Name;
        }
        catch (Exception e)
        {
            Debug.Log("[RelayPatched] Relay failed, connecting directly: " + e.Message);
        }
    }
}
