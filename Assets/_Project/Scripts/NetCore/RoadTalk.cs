using System;
using System.Collections.Generic;

namespace ARO.NetCore
{
    /// <summary>
    /// What players on the same road can say to each other while they drive (docs/MULTIPLAYER.md, "Talking and meeting on the road"). Only words from this list: one byte on the wire, nobody can insult anybody or write to a child,
    /// nothing has to be read by a moderator, and a driver says it with one touch. Free text stays in the convoy's lobby, where it can be reported.
    /// </summary>
    public static class RoadTalk
    {
        public sealed class Word { public readonly byte Id; public readonly string Text, Icon; public Word(byte id, string text, string icon) { Id = id; Text = text; Icon = icon; } }
        /// <summary>The numbers travel: never give a used one to another word. New words go to the end (and StreetRules.Protocol may stay: a game that does not know a word shows nothing).</summary>
        public static readonly Word[] Words =
        {
            new Word(1, "Hello!", "ic_chat"), new Word(2, "Follow me", "ic_road"), new Word(3, "Wait for me", "ic_clock"), new Word(4, "Let's race!", "ic_trophy"),
            new Word(5, "Thank you", "ic_check_circle"), new Word(6, "Sorry!", "ic_shield"), new Word(7, "Nice car!", "ic_car"), new Word(8, "I need help", "ic_wrench"),
        };
        public static Word Find(byte id) { foreach (var w in Words) if (w.Id == id) return w; return null; }
        /// <summary>How long a word stands over a car.</summary>
        public const float ShownS = 5f;
    }

    /// <summary>Not too often: a word every 1.5 seconds and six in half a minute. The same rule holds for what comes in from each other player, so that a changed game cannot flood anybody.</summary>
    public sealed class TalkGate
    {
        public const double Every = 1.5, Window = 30.0; public const int Most = 6; readonly Queue<double> _said = new Queue<double>(); double _last = double.MinValue;
        public bool Try(double now) { while (_said.Count > 0 && now - _said.Peek() > Window) _said.Dequeue(); if (now - _last < Every || _said.Count >= Most) return false; _last = now; _said.Enqueue(now); return true; }
    }

    /// <summary>A place where a player asks the others to come. One for each player; the newest asks counts.</summary>
    public struct MeetPlace
    {
        public const float ThereM = 30f; public const double LastsS = 20 * 60;
        public float X, Z; public double Since;
        public bool On => Since > 0;
        /// <summary>Can this be a place in the world? (It comes from another game.)</summary>
        public static bool Sane(float x, float z) => !(float.IsNaN(x) || float.IsNaN(z)) && Math.Abs(x) < 60000f && Math.Abs(z) < 60000f;
        public bool Over(double now) => !On || now - Since > LastsS || Since - now > 60.0;
        public bool At(float x, float z) => Within(x, z, ThereM);
        /// <summary>Still there: who has come may move a little, so that nobody comes and goes on the edge.</summary>
        public bool Stays(float x, float z) => Within(x, z, ThereM * 1.6f);
        bool Within(float x, float z, float r) { float dx = x - X, dz = z - Z; return dx * dx + dz * dz <= r * r; }
        /// <summary>"2 of 3 are there".</summary>
        public static string Count(int there, int all) => there <= 0 ? "Nobody is there yet" : there >= all ? (all == 2 ? "Both of you are there" : "Everybody is there") : there + " of " + all + " are there";
    }

    /// <summary>What two games tell each other about a friendship.</summary>
    public enum FriendWord : byte { None = 0, Ask = 1, Yes = 2, No = 3, Done = 4 }

    /// <summary>
    /// Becoming friends on the road. Players on a street know each other only by the name on the car. Who asks sends their own player number with the question; the other's game sends its own back only with a yes. Then each game asks
    /// the server for the friendship, and two who ask each other are friends (send_friend_request). Nobody's number is given away without their own touch.
    /// </summary>
    public sealed class FriendAsk
    {
        public enum State { None, Asked, AskedMe, Yes, No, Friends }
        public const double AnswerS = 40.0, AgainS = 90.0;
        public State Now { get; private set; } public string TheirId { get; private set; } double _at = double.MinValue;
        static bool Good(string id) => Guid.TryParse(id, out var g) && g != Guid.Empty;
        /// <summary>Forgets a question that nobody answered.</summary>
        public State Look(double now) { if ((Now == State.Asked || Now == State.AskedMe) && now - _at > AnswerS) Now = State.None; if (Now == State.No && now - _at > AgainS) Now = State.None; return Now; }
        /// <summary>The player asks. False: not now.</summary>
        public bool Ask(double now) { if (Look(now) != State.None || now - _at < 5.0) return false; Now = State.Asked; _at = now; return true; }
        /// <summary>The other one asks. True: show it to the player. Two who ask at the same time have both said yes.</summary>
        public bool AskedBy(string id, double now)
        {
            Look(now); if (!Good(id) || Now == State.Friends || Now == State.Yes || Now == State.AskedMe || Now == State.No) return false; TheirId = id; if (Now == State.Asked) { Now = State.Yes; return true; } Now = State.AskedMe; _at = now; return true;
        }
        /// <summary>The player answers the other one's question. True: tell them.</summary>
        public bool Answer(bool yes, double now) { if (Look(now) != State.AskedMe) return false; Now = yes ? State.Yes : State.No; _at = now; return true; }
        /// <summary>The other one's answer. True when it is one to a question that was asked, or when both had asked at the same time.</summary>
        public bool Answered(bool yes, string id, double now) { Look(now); bool both = yes && Now == State.Yes && TheirId == id; if (both) return true; if (Now != State.Asked || yes && !Good(id)) return false; Now = yes ? State.Yes : State.No; TheirId = yes ? id : null; _at = now; return true; }
        /// <summary>What the server said to the request.</summary>
        public void Done(bool friends) { Now = friends ? State.Friends : State.None; }
    }
}
