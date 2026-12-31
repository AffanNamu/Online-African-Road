using System;
using System.Collections.Generic;
using ARO.Vehicles;
using UnityEngine;

namespace ARO.Multiplayer
{
    /// <summary>Process-wide hooks the game layer fills in so networked puppets can be built without a dependency on game code.</summary>
    public static class NetVisualContext
    {
        public static Dictionary<string, VehicleDefinition> Definitions = new Dictionary<string, VehicleDefinition>();
        public static Material BodyMaterial, WheelMaterial;
        /// <summary>The local player's physics vehicle (null while in menus / before spawning).</summary>
        public static Func<VehicleController> LocalVehicle = () => null;
        public static Func<string> LocalName = () => "Driver";
        /// <summary>The local player's own number on the server; null for somebody who is not signed in. It is given to another player only when this player asks to be friends or says yes to it.</summary>
        public static Func<string> LocalId = () => null;
        /// <summary>The local player's driver look (ARO.NetCore.DriverLook).</summary>
        public static Func<byte> LocalLook = () => 0;
        /// <summary>The live session belongs to a convoy (not to a street where players just meet).</summary>
        public static Func<bool> InConvoy = () => true;
        /// <summary>This player leads the local player's convoy: the leader's game carries the live session, and where that has gone (the convoy's own street) the server's list of members says who it is.</summary>
        public static Func<NetworkVehicle, bool> Leads = v => v.OwnerClientId == Unity.Netcode.NetworkManager.ServerClientId;
        /// <summary>The body behind the local player's truck (null: none) and what to tell the others about it (ARO.NetCore.TrailerNet).</summary>
        public static Func<Trailer> LocalTrailer = () => null;
        public static Func<(byte body, sbyte bend)> LocalTrailerNet = () => (0, 0);
        /// <summary>In a convoy's race: the local player is home, creeps along or drives the wrong way round.</summary>
        public static Func<bool> OffTheRace = () => false;
        /// <summary>A line of text for the player.</summary>
        public static Action<string> Say = _ => { };
    }
}
