using System.Collections.Generic;
using ARO.NetCore;
using UnityEngine;

namespace ARO.Vehicles
{
    /// <summary>
    /// Puts a player's style (VehicleStyle: paint, window tint, wheels, wheel colour) on one vehicle that was built from a vehicle file. Each copy of a vehicle has its own paint material, so no other vehicle changes.
    /// It can be called again with another style, or with an empty one to get the factory look back. Looks only: nothing here touches how the vehicle drives.
    /// </summary>
    public static class VehicleDresser
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Tint = Shader.PropertyToID("_Tint");
        /// <summary>What the vehicle looked like from the factory.</summary>
        sealed class Factory : MonoBehaviour { public Color Paint; public Material PaintMat, WheelMat, Wheels, Glass; public readonly List<Renderer> Windows = new List<Renderer>(); }

        static Color Hex(IReadOnlyList<StyleChoice> from, string id, Color otherwise) { foreach (var c in from) if (c.Id == id && VehicleStyles.TryHex(c.Hex, out float r, out float g, out float b)) return new Color(r, g, b, 1f); return otherwise; }

        public static void Apply(VehicleRig rig, string id, VehicleStyle style)
        {
            if (rig == null || style == null) return; var f = rig.GetComponent<Factory>(); var all = rig.GetComponentsInChildren<Renderer>(true);
            if (f == null)
            {
                f = rig.gameObject.AddComponent<Factory>(); foreach (var r in all) { var m = r.sharedMaterial; if (m == null) continue; if (m.name == id + "_paint") { f.PaintMat = m; f.Paint = m.GetColor(BaseColor); } else if (m == VehicleModelFactory.GlassMaterial) f.Windows.Add(r); }
                if (f.PaintMat == null) { Object.Destroy(f); return; }        // a placeholder: nothing to dress
            }
            var paint = Hex(VehicleStyles.Paints, style.Paint, f.Paint); foreach (var r in all) { var m = r.sharedMaterial; if (m != null && (m.name == id + "_paint" || m.name == id + "_lamp")) m.SetColor(BaseColor, paint); }

            if (style.Windows != "" && f.Windows.Count > 0)
            {
                if (f.Glass == null) f.Glass = new Material(VehicleModelFactory.GlassMaterial) { name = id + "_tint" }; var c = Hex(VehicleStyles.Windows, style.Windows, Color.black); c.a = style.Windows == "black" ? 0.93f : 0.74f; f.Glass.SetColor(Tint, c);
            }
            foreach (var r in f.Windows) if (r != null) r.sharedMaterial = style.Windows != "" ? f.Glass : VehicleModelFactory.GlassMaterial;

            if (f.WheelMat == null && rig.axles != null) foreach (var a in rig.axles) { var r = a.leftVisual != null ? a.leftVisual.GetComponent<MeshRenderer>() : null; if (r != null) { f.WheelMat = r.sharedMaterial; break; } }
            bool own = style.Wheels != "" && VehicleStyles.TakesWheels(VehicleCatalog.Find(id)), coloured = own || style.WheelPaint != ""; if (coloured && f.Wheels == null) f.Wheels = new Material(f.WheelMat != null ? f.WheelMat : f.PaintMat) { name = id + "_wheels" };
            if (coloured) f.Wheels.SetColor(BaseColor, Hex(VehicleStyles.WheelPaints, style.WheelPaint == "" ? "silver" : style.WheelPaint, Color.white));
            if (rig.axles != null) foreach (var a in rig.axles) foreach (var t in new[] { a.leftVisual, a.rightVisual })
            {
                if (t == null || !t.name.StartsWith("wheel_") || !int.TryParse(t.name.Substring(6), out int wheel)) continue;
                foreach (var mf in t.GetComponentsInChildren<MeshFilter>(true))
                {
                    int lod = 0; if (mf.transform != t && !(mf.name.StartsWith("lod") && int.TryParse(mf.name.Substring(3), out lod))) continue; var mesh = VehicleModelFactory.WheelMesh(id, wheel, lod, own ? style.Wheels : "", coloured); if (mesh == null) continue;
                    mf.sharedMesh = mesh; var r = mf.GetComponent<MeshRenderer>(); if (r != null) r.sharedMaterial = coloured ? f.Wheels : f.WheelMat;
                }
            }
        }
    }
}
