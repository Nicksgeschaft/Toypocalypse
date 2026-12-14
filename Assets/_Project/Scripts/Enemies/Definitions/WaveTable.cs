using System;
using System.Collections.Generic;
using Toypocalypse.Core;
using UnityEngine;

namespace Toypocalypse.Enemies
{
    [Serializable]
    public struct WaveMixEntry
    {
        public EnemyDefinition Enemy;

        [Min(0f)]
        public float Weight;
    }

    /// <summary>
    /// One row of the GDD wave curve: from <see cref="StartTime"/> to <see cref="EndTime"/> the target number
    /// of active enemies grows linearly from <see cref="TargetCountStart"/> to <see cref="TargetCountEnd"/>
    /// (for one player; the spawner scales by player count).
    /// </summary>
    [Serializable]
    public struct WaveSegment
    {
        [Tooltip("Run time in seconds.")] public float StartTime;
        [Tooltip("Run time in seconds.")] public float EndTime;
        [Min(0)] public int TargetCountStart;
        [Min(0)] public int TargetCountEnd;
        [Min(0), Tooltip("Enemy tier: 0, +1, +2 ...")] public int Tier;
        [Min(0f), Tooltip("Seconds between elites. 0 = no elites.")] public float EliteInterval;
        public WaveMixEntry[] Mix;
    }

    public enum WaveEventKind : byte
    {
        MiniBoss = 0,
        GlitchChest = 1,
        Boss = 2,
    }

    [Serializable]
    public struct WaveEvent
    {
        [Tooltip("Run time in seconds.")] public float Time;
        public WaveEventKind Kind;

        [Tooltip("Mini-boss or boss to spawn. Several events at the same time spawn together.")]
        public EnemyDefinition Enemy;
    }

    /// <summary>Wave curve and timed events of one level.</summary>
    [CreateAssetMenu(menuName = "Toypocalypse/Content/Wave Table", fileName = "WaveTable")]
    public sealed class WaveTable : ContentDefinition
    {
        [SerializeField] private WaveSegment[] segments = Array.Empty<WaveSegment>();
        [SerializeField] private WaveEvent[] events = Array.Empty<WaveEvent>();

        public IReadOnlyList<WaveSegment> Segments => segments;
        public IReadOnlyList<WaveEvent> Events => events;

        /// <summary>Index of the segment active at <paramref name="runTime"/>, or the last one after the curve ends.</summary>
        public int SegmentIndexAt(float runTime)
        {
            for (int i = 0; i < segments.Length; i++)
            {
                if (runTime < segments[i].EndTime)
                {
                    return i;
                }
            }

            return segments.Length - 1;
        }

        /// <summary>Target number of active enemies for one player at <paramref name="runTime"/>.</summary>
        public int TargetCountAt(float runTime)
        {
            int index = SegmentIndexAt(runTime);
            if (index < 0)
            {
                return 0;
            }

            WaveSegment s = segments[index];
            float length = Mathf.Max(0.001f, s.EndTime - s.StartTime);
            float t = Mathf.Clamp01((runTime - s.StartTime) / length);
            return Mathf.RoundToInt(Mathf.Lerp(s.TargetCountStart, s.TargetCountEnd, t));
        }

        public override void CollectValidationErrors(List<string> errors)
        {
            base.CollectValidationErrors(errors);

            if (segments.Length == 0)
            {
                errors.Add("Needs at least one segment.");
            }

            for (int i = 0; i < segments.Length; i++)
            {
                WaveSegment s = segments[i];
                if (s.EndTime <= s.StartTime)
                {
                    errors.Add($"Segment {i + 1}: end time must be after start time.");
                }

                if (i > 0 && !Mathf.Approximately(s.StartTime, segments[i - 1].EndTime))
                {
                    errors.Add($"Segment {i + 1} does not start where segment {i} ends.");
                }

                if (s.Mix == null || s.Mix.Length == 0)
                {
                    errors.Add($"Segment {i + 1} has no enemy mix.");
                    continue;
                }

                for (int m = 0; m < s.Mix.Length; m++)
                {
                    if (s.Mix[m].Enemy == null)
                    {
                        errors.Add($"Segment {i + 1}, mix entry {m + 1}: enemy is missing.");
                    }
                    else if (!s.Mix[m].Enemy.IsHordeEnemy)
                    {
                        errors.Add($"Segment {i + 1}: '{s.Mix[m].Enemy.name}' is a mini-boss or boss; use an event.");
                    }
                }
            }

            for (int i = 0; i < events.Length; i++)
            {
                WaveEvent e = events[i];
                bool needsEnemy = e.Kind == WaveEventKind.MiniBoss || e.Kind == WaveEventKind.Boss;
                if (needsEnemy && e.Enemy == null)
                {
                    errors.Add($"Event {i + 1} ({e.Kind}) has no enemy.");
                }
            }
        }
    }
}
