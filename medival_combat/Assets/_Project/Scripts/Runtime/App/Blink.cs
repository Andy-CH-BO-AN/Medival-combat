using System;
using System.Collections;
using UnityEngine;

namespace MedievalCombat.App
{
    /// <summary>
    /// The eyelids: they shut, something changes behind them (a scene, the body you wear), and they
    /// open again. Lives on across scenes and runs on unscaled time, so it works while paused.
    /// </summary>
    public sealed class Blink : MonoBehaviour
    {
        private const float ShutSeconds = 0.2f, OpenSeconds = 0.4f;
        /// <summary>A frame that took longer (a scene loading) counts as this much (s).</summary>
        private const float LongestFrame = 0.04f;

        private static Blink _instance;
        private static Texture2D _edge;

        private float _shut;
        private bool _busy;

        /// <summary>From the moment they start to shut until the change behind them is done.</summary>
        public static bool IsBusy => _instance != null && _instance._busy;

        /// <summary>Another scene behind the lids.</summary>
        public static void Into(string scene) => Over(() => GameScenes.Load(scene));

        /// <summary>Shuts the eyes, does <paramref name="change"/>, opens them. Ignored during another blink.</summary>
        public static void Over(Action change)
        {
            if (_instance == null)
            {
                var go = new GameObject("Blink");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<Blink>();
            }

            if (!_instance._busy)
            {
                _instance.StopAllCoroutines(); // still opening from the last one
                _instance.StartCoroutine(_instance.Run(change));
            }
        }

        private IEnumerator Run(Action change)
        {
            _busy = true;
            while (_shut < 1f)
            {
                yield return null;
                _shut = Mathf.MoveTowards(_shut, 1f, Mathf.Min(Time.unscaledDeltaTime, LongestFrame) / ShutSeconds);
            }

            yield return null; // one frame fully shut, before a load holds up the next
            try
            {
                change();
            }
            catch (Exception e)
            {
                Debug.LogException(e); // and open the eyes all the same
            }

            _busy = false;

            yield return null; // the scene is there in the next frame,
            yield return null; // and has drawn once
            while (_shut > 0f)
            {
                yield return null;
                _shut = Mathf.MoveTowards(_shut, 0f, Mathf.Min(Time.unscaledDeltaTime, LongestFrame) / OpenSeconds);
            }
        }

        private void OnGUI()
        {
            GUI.depth = -100; // over everything
            if (_shut > 0f)
            {
                DrawLids(_shut);
            }
        }

        /// <summary>The lids over the whole picture, in OnGUI: 0 open, 1 shut.</summary>
        public static void DrawLids(float shut)
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            Matrix4x4 before = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            if (_edge == null)
            {
                _edge = new Texture2D(1, 32, TextureFormat.RGBA32, false, true) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
                for (int i = 0; i < 32; i++)
                {
                    _edge.SetPixel(0, i, new Color(1f, 1f, 1f, i / 31f));
                }

                _edge.Apply();
            }

            float w = Screen.width, h = Screen.height;
            float s = shut * shut * (3f - 2f * shut);
            float soft = h * 0.14f;
            float lid = s * (h * 0.5f + soft); // the soft edges have passed each other when shut
            Color previous = GUI.color;
            GUI.color = new Color(0.03f, 0.01f, 0.01f, 1f);
            GUI.DrawTexture(new Rect(0f, 0f, w, Mathf.Max(0f, lid - soft)), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0f, h - Mathf.Max(0f, lid - soft), w, Mathf.Max(0f, lid - soft)), Texture2D.whiteTexture);
            // The texture's top is opaque: as it is for the upper lid, turned over for the lower one.
            GUI.DrawTexture(new Rect(0f, lid - soft, w, soft), _edge);
            GUI.DrawTextureWithTexCoords(new Rect(0f, h - lid, w, soft), _edge, new Rect(0f, 1f, 1f, -1f));
            GUI.color = previous;
            GUI.matrix = before;
        }
    }
}
