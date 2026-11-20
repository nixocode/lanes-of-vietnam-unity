using System.Collections.Generic;
using System.Runtime.InteropServices;
using LanesOfVietnam.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace LanesOfVietnam.View.UI
{
    /// <summary>
    /// The mark key (W3; the owner, 2026-10-19: the thinking view "with a mark key"). M marks the moment: the operation,
    /// its seed, who is playing what, the tick, where the camera is, and every command the match has applied, enough to
    /// put the match back exactly where he saw it (Sim/Marks.cs). The marks are kept in the browser from match to match;
    /// the MARKS button under the top bar downloads them as marks.txt, for `simcs replay` and a capture's `replay=`.
    /// </summary>
    public sealed class MarksView
    {
        public const string Key = "lov.marks";
        private readonly GameRoot _root;
        private readonly List<Mark> _marks;
        /// <summary>"MARKS · 3 · SAVE": shown once there is a mark.</summary>
        public readonly Button Pill;
        public int Count => _marks.Count;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void LovMarks_Save(string name, string text);
#endif

        public MarksView(GameRoot root, VisualElement parent)
        {
            _root = root;
            _marks = Marks.Read(PlayerPrefs.GetString(Key, ""));
            Pill = new Button(Save) { name = "marks", focusable = false };
            Pill.AddToClassList("marks");
            parent.Add(Pill);
            Refresh();
        }

        /// <summary>Mark this moment, and keep it.</summary>
        public Mark Take()
        {
            var st = _root.Driver.State;
            var m = new Mark
            {
                Scenario = _root.Scenario.Id, Seed = _root.Seed, Player = _root.Options.Player, Level = _root.Level,
                Length = _root.Options.Length, Tick = st.Tick, CameraX = _root.CameraRig != null ? _root.CameraRig.X : 0,
            };
            m.Log.AddRange(_root.Driver.Match.Log);
            _marks.Add(m);
            PlayerPrefs.SetString(Key, Marks.Write(_marks));
            PlayerPrefs.Save();
            Debug.Log($"[LOV] mark {_marks.Count - 1}: {m.Scenario} seed {m.Seed} tick {m.Tick} x {m.CameraX:F1}, {m.Log.Count} commands");
            Refresh();
            return m;
        }

        /// <summary>Hand them over: downloaded as marks.txt in the browser; outside it, written beside the game's own files.</summary>
        public void Save()
        {
            if (_marks.Count == 0) return;
            string text = Marks.Write(_marks);
#if UNITY_WEBGL && !UNITY_EDITOR
            LovMarks_Save("marks.txt", text);
#else
            string path = System.IO.Path.Combine(Application.persistentDataPath, "marks.txt");
            System.IO.File.WriteAllText(path, text);
            Debug.Log($"[LOV] marks saved to {path}");
#endif
        }

        /// <summary>Forget them (Shift and M).</summary>
        public void Clear()
        {
            _marks.Clear();
            PlayerPrefs.DeleteKey(Key);
            Refresh();
        }

        private void Refresh()
        {
            Pill.text = $"MARKS · {_marks.Count} · SAVE";
            Pill.style.display = _marks.Count > 0 && CaptureSettings.Active == null ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
