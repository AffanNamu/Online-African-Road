using ARO.Backend;
using UnityEngine;

namespace ARO.Vehicles
{
    /// <summary>
    /// The vehicle files (NetCore.VehicleAsset). They are part of the game's data, except in a web build made with -phoneTextures: a page keeps that whole data file in memory for as long as it is open, and the vehicles alone were 100 of its 256 MB,
    /// so there they lie beside the game (StreamingAssets/Vehicles, packed) and only the ones on the road are read. docs/TOUCH_CONTROLS.md, "The memory of a phone".
    /// </summary>
    public static class VehicleFiles
    {
        /// <summary>The bytes of a vehicle file, or null when there is none.</summary>
        public static byte[] Read(string name)
        {
            var file = Resources.Load<TextAsset>("Vehicles/" + name); if (file != null) { var b = file.bytes; Resources.UnloadAsset(file); return b; }
            var packed = WebBridge.IsWeb ? WebBridge.File(Application.streamingAssetsPath + "/Vehicles/" + name + ".bytes.gz") : null; if (packed == null || packed.Length < 20) return null;
            return ARO.NetCore.PackedText.IsPacked(packed) ? ARO.NetCore.PackedText.Unzip(packed) : packed[0] == '<' ? null : packed;         // some hosts unpack it on the way; and a page instead of a file is a host's way to say it has none
        }
    }
}
