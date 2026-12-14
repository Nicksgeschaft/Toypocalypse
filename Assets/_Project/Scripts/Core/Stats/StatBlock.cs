using System.Collections.Generic;

namespace Toypocalypse.Core
{
    /// <summary>
    /// Base values plus modifiers of one character, evaluated with the GDD stacking rules:
    /// 1. Flat values add to the base value.
    /// 2. Percent values of the same source add up.
    /// 3. Different sources multiply.
    /// final = (base + sum(flat)) * product over sources of (1 + sum(percent of that source))
    /// Results are cached and only recomputed after a change.
    /// </summary>
    public sealed class StatBlock
    {
        private readonly List<Entry> entries = new List<Entry>(32);
        private StatValues baseValues;
        private StatValues finalValues;
        private bool dirty = true;

        public StatBlock(StatValues baseValues)
        {
            this.baseValues = baseValues;
        }

        /// <summary>Increases every time the final values change. Lets readers detect changes cheaply.</summary>
        public int Version { get; private set; }

        public StatValues Base => baseValues;

        public StatValues Final
        {
            get
            {
                if (dirty)
                {
                    Recalculate();
                }

                return finalValues;
            }
        }

        public void SetBase(StatValues values)
        {
            baseValues = values;
            dirty = true;
        }

        /// <summary>Adds a modifier owned by <paramref name="ownerKey"/> (e.g. the passive's content id).</summary>
        public void Add(uint ownerKey, StatModifier modifier)
        {
            entries.Add(new Entry(ownerKey, modifier));
            dirty = true;
        }

        /// <summary>Removes every modifier of the owner. Returns how many were removed.</summary>
        public int RemoveAll(uint ownerKey)
        {
            int removed = 0;
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                if (entries[i].OwnerKey == ownerKey)
                {
                    entries.RemoveAt(i);
                    removed++;
                }
            }

            if (removed > 0)
            {
                dirty = true;
            }

            return removed;
        }

        /// <summary>Replaces all modifiers of the owner, e.g. when a passive gains a level.</summary>
        public void Replace(uint ownerKey, IReadOnlyList<StatModifier> modifiers)
        {
            RemoveAll(ownerKey);
            for (int i = 0; i < modifiers.Count; i++)
            {
                entries.Add(new Entry(ownerKey, modifiers[i]));
            }

            dirty = true;
        }

        private void Recalculate()
        {
            for (int s = 0; s < StatIds.Count; s++)
            {
                StatId stat = (StatId)s;
                float flat = 0f;

                // Percent sum per source, indexed by StatSource (RunPassive, Meta, Augment, CharacterPassive, Temporary).
                float p0 = 0f, p1 = 0f, p2 = 0f, p3 = 0f, p4 = 0f;

                for (int i = 0; i < entries.Count; i++)
                {
                    StatModifier m = entries[i].Modifier;
                    if (m.Stat != stat)
                    {
                        continue;
                    }

                    if (m.Kind == ModifierKind.Flat)
                    {
                        flat += m.Value;
                        continue;
                    }

                    switch ((int)m.Source)
                    {
                        case 0: p0 += m.Value; break;
                        case 1: p1 += m.Value; break;
                        case 2: p2 += m.Value; break;
                        case 3: p3 += m.Value; break;
                        default: p4 += m.Value; break;
                    }
                }

                float multiplier = (1f + p0) * (1f + p1) * (1f + p2) * (1f + p3) * (1f + p4);
                finalValues.Set(stat, (baseValues.Get(stat) + flat) * multiplier);
            }

            dirty = false;
            Version++;
        }

        private readonly struct Entry
        {
            public readonly uint OwnerKey;
            public readonly StatModifier Modifier;

            public Entry(uint ownerKey, StatModifier modifier)
            {
                OwnerKey = ownerKey;
                Modifier = modifier;
            }
        }
    }
}
