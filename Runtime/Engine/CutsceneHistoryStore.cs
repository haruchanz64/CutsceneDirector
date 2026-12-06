using System;
using System.Collections.Generic;
using CutsceneDirector.Runtime.Core;
using UnityEngine;

namespace CutsceneDirector.Runtime.Engine
{
    /// <summary>
    /// Default in-memory <see cref="ICutsceneHistoryStore"/> tracking played cutscene IDs for the current session.
    /// </summary>
    public sealed class InMemoryCutsceneHistoryStore : ICutsceneHistoryStore
    {
        private readonly HashSet<string> _playedIds = new HashSet<string>(StringComparer.Ordinal);

        public IReadOnlyCollection<string> PlayedIds => _playedIds;

        public bool HasPlayed(string cutsceneId)
        {
            return !string.IsNullOrWhiteSpace(cutsceneId) && _playedIds.Contains(cutsceneId.Trim());
        }

        public void MarkPlayed(string cutsceneId)
        {
            if (!string.IsNullOrWhiteSpace(cutsceneId))
            {
                _playedIds.Add(cutsceneId.Trim());
            }
        }

        public void Clear(string cutsceneId)
        {
            if (!string.IsNullOrWhiteSpace(cutsceneId))
            {
                _playedIds.Remove(cutsceneId.Trim());
            }
        }

        public void ClearAll()
        {
            _playedIds.Clear();
        }
    }

    /// <summary>
    /// <see cref="PlayerPrefs"/>-backed <see cref="ICutsceneHistoryStore"/> for simple cross-session persistence.
    /// </summary>
    public sealed class PlayerPrefsCutsceneHistoryStore : ICutsceneHistoryStore
    {
        private const string IndexKeySuffix = "__INDEX__";
        private readonly string _keyPrefix;
        private readonly HashSet<string> _knownIds = new HashSet<string>(StringComparer.Ordinal);

        public PlayerPrefsCutsceneHistoryStore(string keyPrefix = "CutsceneDirector.Played.")
        {
            _keyPrefix = string.IsNullOrEmpty(keyPrefix) ? "CutsceneDirector.Played." : keyPrefix;
            LoadIndex();
        }

        public bool HasPlayed(string cutsceneId)
        {
            if (string.IsNullOrWhiteSpace(cutsceneId))
            {
                return false;
            }

            string key = cutsceneId.Trim();
            return _knownIds.Contains(key) || PlayerPrefs.GetInt(_keyPrefix + key, 0) == 1;
        }

        public void MarkPlayed(string cutsceneId)
        {
            if (string.IsNullOrWhiteSpace(cutsceneId))
            {
                return;
            }

            string key = cutsceneId.Trim();
            _knownIds.Add(key);
            PlayerPrefs.SetInt(_keyPrefix + key, 1);
            SaveIndex();
        }

        public void Clear(string cutsceneId)
        {
            if (string.IsNullOrWhiteSpace(cutsceneId))
            {
                return;
            }

            string key = cutsceneId.Trim();
            _knownIds.Remove(key);
            PlayerPrefs.DeleteKey(_keyPrefix + key);
            SaveIndex();
        }

        public void ClearAll()
        {
            foreach (string id in _knownIds)
            {
                PlayerPrefs.DeleteKey(_keyPrefix + id);
            }

            _knownIds.Clear();
            PlayerPrefs.DeleteKey(_keyPrefix + IndexKeySuffix);
            PlayerPrefs.Save();
        }

        private void LoadIndex()
        {
            string raw = PlayerPrefs.GetString(_keyPrefix + IndexKeySuffix, string.Empty);
            if (string.IsNullOrEmpty(raw))
            {
                return;
            }

            string[] parts = raw.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                _knownIds.Add(parts[i]);
            }
        }

        private void SaveIndex()
        {
            PlayerPrefs.SetString(_keyPrefix + IndexKeySuffix, string.Join("\n", _knownIds));
            PlayerPrefs.Save();
        }
    }
}
