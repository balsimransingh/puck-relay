using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Threading;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;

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

public class RelayMenu : MonoBehaviour
{
    const float Width = 340, Row = 42, Gap = 8;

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
        font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial" }, 15);

        panel = Solid(Rgb(17, 22, 31));
        accent = Solid(Rgb(79, 195, 247));
        idle = Solid(Rgb(31, 39, 53));
        hover = Solid(Rgb(45, 57, 76));
        chosen = Solid(Rgb(29, 62, 88));

        Color white = Rgb(236, 242, 248), grey = Rgb(138, 152, 171), blue = Rgb(79, 195, 247);
        title = Text(18, white, TextAnchor.MiddleLeft, FontStyle.Bold);
        hint = Text(12, grey, TextAnchor.MiddleRight, FontStyle.Normal);
        nameText = Text(15, white, TextAnchor.MiddleLeft, FontStyle.Normal);
        badge = Text(11, blue, TextAnchor.MiddleRight, FontStyle.Bold);
        footer = Text(12, grey, TextAnchor.MiddleCenter, FontStyle.Normal);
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
        }
        if (!open) return;

        // The game can unload textures between scenes, so rebuild them if needed.
        if (panel == null) BuildStyles();

        var relays = Relays.All;
        float height = 64 + (Row + Gap) * (relays.Count + 1) + 48;
        float x = (Screen.width - Width) / 2f, y = 90;

        GUI.DrawTexture(new Rect(x, y, Width, height), panel);
        GUI.DrawTexture(new Rect(x, y, Width, 4), accent);
        GUI.Label(new Rect(x + 20, y + 16, 200, 30), "PUCK RELAY", title);
        GUI.Label(new Rect(x + Width - 140, y + 16, 120, 30), "F7 to close", hint);

        float rowY = y + 60;
        Option(x, rowY, "Direct");
        foreach (Relay r in relays)
        {
            rowY += Row + Gap;
            Option(x, rowY, r.Name);
        }
        GUI.Label(new Rect(x + 16, rowY + Row + 8, Width - 32, 40), error == "" ? "Applies the next time you join a server" : error, footer);
    }

    void Option(float x, float y, string name)
    {
        bool selected = name == current;
        if (GUI.Button(new Rect(x + 16, y, Width - 32, Row), "", selected ? chosenButton : idleButton)) Pick(name);
        if (selected)
        {
            GUI.DrawTexture(new Rect(x + 16, y, 4, Row), accent);
            GUI.Label(new Rect(x + Width - 128, y, 100, Row), "SELECTED", badge);
        }
        GUI.Label(new Rect(x + 34, y, Width - 160, Row), name, nameText);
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
            Relay relay = Relays.Current;
            if (relay == null) return;
            // Leave local and practice games alone.
            if (__0.StartsWith("127.") || __0.StartsWith("0.") || __0.StartsWith("10.") || __0.StartsWith("192.168.")) return;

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
        }
        catch (Exception e)
        {
            Debug.Log("[RelayPatched] Relay failed, connecting directly: " + e.Message);
        }
    }
}
