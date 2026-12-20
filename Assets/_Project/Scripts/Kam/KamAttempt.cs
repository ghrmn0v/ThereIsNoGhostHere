using System;
using Unity.Netcode;

namespace ThereIsNoGhostHere.Kam
{
    public enum KamAttemptStage : byte { Closed, Playing, Success }

    public struct KamAttempt : INetworkSerializable, IEquatable<KamAttempt>
    {
        public uint Id;
        public KamTaskType Task;
        public KamAttemptStage Stage;
        public byte Tier, Length, Progress, Mask, Seed;
        public bool Retrying, Held;
        public double Started, HoldStarted;
        public int TargetA, TargetB, CurrentA, CurrentB;

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref Id); s.SerializeValue(ref Task); s.SerializeValue(ref Stage);
            s.SerializeValue(ref Tier); s.SerializeValue(ref Length); s.SerializeValue(ref Progress);
            s.SerializeValue(ref Mask); s.SerializeValue(ref Seed); s.SerializeValue(ref Retrying);
            s.SerializeValue(ref Held); s.SerializeValue(ref Started); s.SerializeValue(ref HoldStarted);
            s.SerializeValue(ref TargetA); s.SerializeValue(ref TargetB);
            s.SerializeValue(ref CurrentA); s.SerializeValue(ref CurrentB);
        }

        public bool Equals(KamAttempt b) => Id == b.Id && Task == b.Task && Stage == b.Stage &&
            Tier == b.Tier && Length == b.Length && Progress == b.Progress && Mask == b.Mask &&
            Seed == b.Seed && Retrying == b.Retrying && Held == b.Held && Started == b.Started &&
            HoldStarted == b.HoldStarted && TargetA == b.TargetA && TargetB == b.TargetB &&
            CurrentA == b.CurrentA && CurrentB == b.CurrentB;
    }
}
