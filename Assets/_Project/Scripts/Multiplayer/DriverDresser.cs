using System.Collections.Generic;
using ARO.NetCore;
using UnityEngine;

namespace ARO.Multiplayer
{
    /// <summary>Gives the driver of a vehicle the player's own look (ARO.NetCore.DriverLook): the driver's meshes are copied once per model and look and shared by everyone who wears it.</summary>
    public static class DriverDresser
    {
        static readonly Dictionary<(Mesh, byte), Mesh> _made = new Dictionary<(Mesh, byte), Mesh>();

        /// <summary>True when there is a driver to dress. Works on any vehicle whose driver is a skinned mesh (the vehicle files); the placeholder boxes have none.</summary>
        public static bool Dress(GameObject vehicle, byte look)
        {
            bool found = false;
            foreach (var r in vehicle.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                found = true; var m = r.sharedMesh; if (look == 0 || m == null || !m.isReadable) continue;
                if (!_made.TryGetValue((m, look), out var worn)) _made[(m, look)] = worn = Copy(m, look);
                r.sharedMesh = worn;
            }
            return found;
        }

        static Mesh Copy(Mesh m, byte look)
        {
            var c = m.colors32; var p = new List<Vector4>(); m.GetUVs(0, p); var w = m.boneWeights; int n = m.vertexCount;
            if (c.Length != n || p.Count != n || w.Length != n) return m;
            var col = new byte[n * 4]; var par = new byte[n * 4]; var arm = new bool[n];
            for (int i = 0; i < n; i++)
            {
                col[i * 4] = c[i].r; col[i * 4 + 1] = c[i].g; col[i * 4 + 2] = c[i].b; col[i * 4 + 3] = c[i].a;
                for (int k = 0; k < 4; k++) par[i * 4 + k] = (byte)Mathf.RoundToInt(Mathf.Clamp01(p[i][k]) * 255f);
                arm[i] = w[i].boneIndex0 != 0;                     // bone 0 is the body, the others are the arms (vehicle_kit/driver.py)
            }
            DriverLook.Dress(col, par, arm, look);
            for (int i = 0; i < n; i++) c[i] = new Color32(col[i * 4], col[i * 4 + 1], col[i * 4 + 2], col[i * 4 + 3]);
            var worn = Object.Instantiate(m); worn.name = m.name + "_look" + look; worn.colors32 = c; return worn;
        }
    }
}
