using UnityEngine;

// Tags objects placed by the regional art pass (Editor/AgriFarmArtPass.cs), so it can find and rebuild them
// without ever touching hand-made or gameplay objects. No runtime behaviour.
[DisallowMultipleComponent]
public class ArtMarker : MonoBehaviour { }
