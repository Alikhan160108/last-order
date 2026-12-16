using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LastOrder
{
    public class UiRuntime : MonoBehaviour
    {
        const float ScanInterval = 0.25f;

        readonly Dictionary<Text, (string source, string shown)> texts = new Dictionary<Text, (string, string)>();
        readonly List<Text> stale = new List<Text>();
        readonly List<Text> keys = new List<Text>();
        float nextScan;
        int version = -1;
        GameObject autoSelected;

        public static UiRuntime Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance != null) return;
            var go = new GameObject("UiRuntime");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<UiRuntime>();
        }

        void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;

        void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            texts.Clear();
            Scan();
            Translate(true);
        }

        void Scan()
        {
            foreach (var t in Resources.FindObjectsOfTypeAll<Text>())
                if (t != null && t.gameObject.scene.IsValid() && !texts.ContainsKey(t))
                    texts[t] = (null, null);
        }

        void LateUpdate()
        {
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + ScanInterval;
                Scan();
            }
            bool changed = version != Loc.Version;
            version = Loc.Version;
            Translate(changed);
            Navigate();
        }

        void Translate(bool force)
        {
            stale.Clear();
            keys.Clear();
            keys.AddRange(texts.Keys);
            foreach (var t in keys)
            {
                if (t == null) { stale.Add(t); continue; }
                var (source, shown) = texts[t];
                string current = t.text;
                if (!force && (ReferenceEquals(current, shown) || current == shown)) continue;
                if (current != shown || source == null) source = current;
                shown = Loc.T(source);
                if (!ReferenceEquals(shown, current)) t.text = shown;
                texts[t] = (source, shown);
            }
            foreach (var t in stale) texts.Remove(t);
        }

        void Navigate()
        {
            var es = EventSystem.current;
            if (es == null) return;
            var selected = es.currentSelectedGameObject;
            if (!Controls.UsingGamepad)
            {
                if (selected != null && selected == autoSelected) es.SetSelectedGameObject(null);
                autoSelected = null;
                return;
            }
            if (selected != null && selected.activeInHierarchy && selected.TryGetComponent(out Selectable s) && s.IsInteractable()) return;
            var best = FirstSelectable();
            if (best == null) return;
            es.SetSelectedGameObject(best.gameObject);
            autoSelected = best.gameObject;
        }

        static Selectable FirstSelectable()
        {
            Selectable best = null;
            float bestScore = float.MaxValue;
            foreach (var s in Selectable.allSelectablesArray)
            {
                if (s == null || !s.IsInteractable() || s.navigation.mode == Navigation.Mode.None) continue;
                var canvas = s.GetComponentInParent<Canvas>();
                if (canvas == null || !canvas.isActiveAndEnabled) continue;
                Vector3 p = s.transform.position;
                float score = -p.y * 10f + p.x - canvas.sortingOrder * 100000f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = s;
                }
            }
            return best;
        }
    }
}
