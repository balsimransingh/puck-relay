namespace UnityEngine {
 public enum EventType { KeyDown = 4, Repaint = 7 }
 public sealed class Event { public static Event current { get { return null; } } public EventType type { get { return 0; } } public KeyCode keyCode { get { return 0; } } public Vector2 mousePosition { get { return new Vector2(); } } }
 public sealed class GUIStyleState { public Texture2D background { get; set; } public Color textColor { get; set; } }
 public sealed class GUIStyle { public GUIStyleState normal { get; set; } public GUIStyleState hover { get; set; } public GUIStyleState active { get; set; }
   public Font font { get; set; } public int fontSize { get; set; } public FontStyle fontStyle { get; set; } public TextAnchor alignment { get; set; } public bool wordWrap { get; set; } }
 public class GUI { public static bool Button(Rect position,string text,GUIStyle style){return false;} public static void Label(Rect position,string text,GUIStyle style){}
   public static void DrawTexture(Rect position,Texture image){} } }
