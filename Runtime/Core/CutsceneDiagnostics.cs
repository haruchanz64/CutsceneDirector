using System;
using System.Collections.Generic;
using UnityEngine;

namespace CutsceneDirector.Runtime.Core
{
    /// <summary>
    /// Fixed-capacity ring buffer of <see cref="CutsceneTraceEntry"/> records used by the Live Debugger and tests.
    /// </summary>
    public sealed class CutsceneTraceLog
    {
        private readonly List<CutsceneTraceEntry> _entries;
        private readonly int _capacity;

        public IReadOnlyList<CutsceneTraceEntry> Entries => _entries;
        public int Count => _entries.Count;

        public event Action<CutsceneTraceEntry> EntryRecorded;

        public CutsceneTraceLog(int capacity = 512)
        {
            _capacity = Mathf.Max(16, capacity);
            _entries = new List<CutsceneTraceEntry>(Mathf.Min(_capacity, 128));
        }

        public void Record(CutsceneTraceKind kind, string cutsceneId, double timelineTime, string message)
        {
            var entry = new CutsceneTraceEntry(Time.realtimeSinceStartup, timelineTime, kind, cutsceneId, message);
            if (_entries.Count >= _capacity)
            {
                _entries.RemoveAt(0);
            }

            _entries.Add(entry);
            EntryRecorded?.Invoke(entry);
        }

        public void Clear()
        {
            _entries.Clear();
        }
    }
}
