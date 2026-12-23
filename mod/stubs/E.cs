namespace UnityEngine.UIElements {
 public class VisualElement { public bool enabledSelf { get { return true; } } public void SetEnabled(bool value){} }
 public sealed class UIDocument : UnityEngine.MonoBehaviour { public VisualElement rootVisualElement { get { return null; } } } }
