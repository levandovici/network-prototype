using System.Collections.Generic;
using UnityEngine;

namespace NetProto.Game
{
    /// <summary>
    /// Jitter buffer for unreliable transform snapshots. Snapshots are stamped with
    /// the receiver-local arrival time and rendered ~<see cref="delay"/> seconds in
    /// the past, which absorbs latency spikes up to the delay without stalling.
    /// </summary>
    public sealed class SnapshotBuffer
    {
        struct Snapshot
        {
            public float Time;
            public Vector3 Position;
            public Quaternion Rotation;
        }

        const int Capacity = 40;
        readonly List<Snapshot> _snapshots = new List<Snapshot>(Capacity);
        readonly float _delay;

        public SnapshotBuffer(float delaySeconds = 0.12f)
        {
            _delay = delaySeconds;
        }

        public void Add(Vector3 position, Quaternion rotation)
        {
            if (_snapshots.Count >= Capacity) _snapshots.RemoveAt(0);
            _snapshots.Add(new Snapshot { Time = UnityEngine.Time.unscaledTime, Position = position, Rotation = rotation });
        }

        /// <summary>Moves <paramref name="target"/> to the buffered position for (now - delay).</summary>
        public void Apply(Transform target)
        {
            int count = _snapshots.Count;
            if (count == 0) return;

            float renderTime = UnityEngine.Time.unscaledTime - _delay;

            if (renderTime <= _snapshots[0].Time)
            {
                target.SetPositionAndRotation(_snapshots[0].Position, _snapshots[0].Rotation);
            }
            else if (renderTime >= _snapshots[count - 1].Time)
            {
                // Buffer underrun: ease toward the newest snapshot instead of snapping.
                var newest = _snapshots[count - 1];
                target.position = Vector3.Lerp(target.position, newest.Position, 0.2f);
                target.rotation = Quaternion.Slerp(target.rotation, newest.Rotation, 0.2f);
            }
            else
            {
                for (int i = count - 1; i > 0; i--)
                {
                    if (_snapshots[i - 1].Time <= renderTime)
                    {
                        var a = _snapshots[i - 1];
                        var b = _snapshots[i];
                        float span = b.Time - a.Time;
                        float t = span > 0.0001f ? (renderTime - a.Time) / span : 0f;
                        target.SetPositionAndRotation(
                            Vector3.LerpUnclamped(a.Position, b.Position, t),
                            Quaternion.SlerpUnclamped(a.Rotation, b.Rotation, t));
                        return;
                    }
                }
                target.SetPositionAndRotation(_snapshots[0].Position, _snapshots[0].Rotation);
            }
        }

        public void Clear() => _snapshots.Clear();
    }
}
