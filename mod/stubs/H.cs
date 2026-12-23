namespace HarmonyLib {
 public class HarmonyAttribute : System.Attribute {}
 public class HarmonyPatch : HarmonyAttribute { public HarmonyPatch(System.Type declaringType, string methodName){} public HarmonyPatch(System.Type declaringType, string methodName, System.Type[] argumentTypes){} }
 public class Harmony { public Harmony(string id){} public void PatchAll(){} public void UnpatchSelf(){} }
}
