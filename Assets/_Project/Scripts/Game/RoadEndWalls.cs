using ARO.NetCore;
using ARO.World;
using UnityEngine;

namespace ARO.Game
{
    /// <summary>The solid walls that close the cut ends of a map's run-on roads (NetCore.RoadEnds). What is seen there, the barriers and signs of road works, comes with the route's props.</summary>
    public static class RoadEndWalls
    {
        public static void Build(RouteDefinition route)
        {
            var walls = RoadEnds.Walls(route.Model); if (walls.Count == 0) return; var root = new GameObject("RoadEndWalls").transform;
            foreach (var w in walls)
            {
                var g = new GameObject("Wall"); g.transform.SetParent(root, false); g.transform.SetPositionAndRotation(new Vector3(w.At.X, w.At.Y + 2.5f, w.At.Z), Quaternion.LookRotation(new Vector3(-w.Along.Z, 0f, w.Along.X)));
                var b = g.AddComponent<BoxCollider>(); b.size = new Vector3(w.Half * 2f, 7f, 1f);
            }
            Debug.Log("[Road] " + walls.Count + " cut ends closed");
        }
    }
}
