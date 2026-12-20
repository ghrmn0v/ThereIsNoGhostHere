using System;
using UnityEngine;

namespace ThereIsNoGhostHere.Kam
{
    [Serializable]
    public sealed class KamPuzzleTier
    {
        [Range(2, 6)] public int wirePairs = 3;
        public bool wireObstacles, orderedWires;
        [Min(0)] public float wireTimeLimit, wireWindowPeriod;
        [Range(1, 3)] public int doorLanes = 1;
        [Min(.3f)] public float doorPeriod = 3f;
        [Range(.03f, .45f)] public float doorHalfZone = .2f;
        public bool doorHold;
        [Range(2, 35)] public int radioTolerance = 20;
        [Range(1, 4)] public int harmonics = 1;
        public bool radioPhase;
        [Min(0)] public float radioHold;
    }

    public static class KamPuzzleRules
    {
        public static int WireColor(KamAttempt a, int row) => (row + a.Seed) % 6;
        public static int OrderedWire(KamAttempt a) => (a.Progress + a.Seed) % a.Length;

        public static bool WireWindowOpen(KamAttempt a, KamPuzzleTier tier, double now) =>
            tier.wireWindowPeriod <= 0 || Mathf.Repeat((float)(now - a.Started), tier.wireWindowPeriod) <
            tier.wireWindowPeriod * .65f;

        public static float DoorPeriod(KamAttempt a, KamPuzzleTier tier, int lane) =>
            tier.doorPeriod * (tier.doorHold ? 1f + ((a.Seed + lane) % 3 - 1) * .18f : 1f);

        public static float DoorPosition(KamAttempt a, KamPuzzleTier tier, int lane, double now) =>
            Mathf.Repeat((float)(now - a.Started) / DoorPeriod(a, tier, lane) + lane * .19f, 1f);

        public static float DoorTarget(KamAttempt a, int lane) => .32f + ((a.Seed + lane * 3) % 7) * .06f;
        public static int DoorKey(KamAttempt a, int lane) => a.Tier == 0 ? 0 : (a.Seed + lane) % 2;

        public static bool InDoorWindow(KamAttempt a, KamPuzzleTier tier, double now, float tolerance)
        {
            float position = DoorPosition(a, tier, a.Progress, now);
            float distance = Mathf.Abs(position - DoorTarget(a, a.Progress));
            return distance <= tier.doorHalfZone + tolerance / DoorPeriod(a, tier, a.Progress);
        }

        public static bool RadioMatches(KamAttempt a, KamPuzzleTier tier) =>
            Mathf.Abs(a.CurrentA - a.TargetA) <= tier.radioTolerance &&
            (!tier.radioPhase || Mathf.Abs(a.CurrentB - a.TargetB) <= tier.radioTolerance);

        public static float Wave(float x, int frequency, int phase, int harmonics)
        {
            float angle = x * Mathf.PI * 2f * (1f + frequency * .045f) + phase * .0628f;
            float wave = Mathf.Sin(angle);
            for (int i = 2; i <= harmonics; i++)
                wave += Mathf.Sin(angle * i) * (.42f / i);
            return wave;
        }
    }
}
