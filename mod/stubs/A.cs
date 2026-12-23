namespace UnityEngine {
 public sealed class AudioClip : Object { public static AudioClip Create(string name,int lengthSamples,int channels,int frequency,bool stream){return null;} public bool SetData(float[] data,int offsetSamples){return true;} }
 public sealed class AudioSource : Behaviour { public void PlayOneShot(AudioClip clip,float volumeScale){} } }
