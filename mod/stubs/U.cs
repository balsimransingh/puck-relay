namespace UnityEngine {
 public class Object { public static void DontDestroyOnLoad(Object target){} public static void Destroy(Object obj){}
   public static T[] FindObjectsOfType<T>() where T:Object { return null; }
   public static bool operator ==(Object x, Object y){return true;} public static bool operator !=(Object x, Object y){return false;} }
 public class Component:Object{ public GameObject gameObject { get { return null; } } } public class Behaviour:Component{} public class MonoBehaviour:Behaviour{}
 public class GameObject:Object { public GameObject(string name){} public T AddComponent<T>() where T:Component { return null; } }
 public struct Vector2 { public float x, y; }
 public struct Rect { public Rect(float x,float y,float width,float height){} public bool Contains(Vector2 point){return false;} }
 public struct Color { public float r,g,b,a; public Color(float r,float g,float b,float a){this.r=r;this.g=g;this.b=b;this.a=a;} }
 public class Texture:Object{}
 public sealed class Texture2D:Texture { public Texture2D(int width,int height){} public void SetPixel(int x,int y,Color color){} public void Apply(){} }
 public sealed class Screen { public static int width { get { return 0; } } }
 public enum KeyCode { F7 = 288 }
 public class Application { public static string dataPath { get { return null; } } }
 public class Debug { public static void Log(object message){} } }
