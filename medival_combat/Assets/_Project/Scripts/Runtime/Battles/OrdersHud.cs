using System;
using System.Collections.Generic;
using MedievalCombat.App;
using UnityEngine;

namespace MedievalCombat.Battles
{
    /// <summary>Whom he talks to, what he can tell them, and what they were told last; and a mark where they were sent. Only while he does, or asks for it.</summary>
    public sealed class OrdersHud : MonoBehaviour
    {
        private PlayerOrders _orders;
        private Func<bool> _hides, _asks;
        private Texture2D _mark;

        /// <param name="hides">Something else is on the screen.</param>
        /// <param name="asks">He wants to see it, whether he gives an order or not.</param>
        public void Show(PlayerOrders orders, Func<bool> hides = null, Func<bool> asks = null)
        {
            (_orders, _hides, _asks) = (orders, hides, asks);
            _mark = BattleHud.Wedge();
        }

        private void OnDestroy() => Destroy(_mark);

        private void OnGUI()
        {
            if (_orders == null || !(_orders.IsShown || (_orders.IsHeard && _asks != null && _asks())) || (_hides != null && _hides()) || GamePause.IsPaused || Event.current.type != EventType.Repaint)
            {
                return;
            }

            MenuStyle.Fit();
            const float left = 60f, width = 330f, line = 38f;
            float top = MenuStyle.Height * 0.36f;
            (int free, int busy) = _orders.Count(_orders.Selected);
            var says = new List<string> { "1　跟我走", "2　守準心指的地方", "3　進攻" };
            if (!_orders.AreAllArchers)
            {
                says.Add(_orders.AreClosed ? "4　散開" : "4　結陣");
            }

            if (_orders.HasArchers)
            {
                says.Add(_orders.HoldsFire ? "5　放箭" : "5　停火");
            }

            if (_orders.HasChoice)
            {
                says.Add("Tab　換一群人");
            }

            MenuStyle.Fill(new Rect(left - 20f, top - 14f, width, 100f + says.Count * line), new Color(0f, 0f, 0f, 0.5f));
            MenuStyle.Word(new Rect(left, top, width, 44f), $"{PlayerOrders.Name(_orders.Selected)}　{free} 人", MenuStyle.Row, MenuStyle.Gold);
            float y = top + 48f;
            foreach (string what in says)
            {
                MenuStyle.Word(new Rect(left, y, width, line), what, MenuStyle.RowLabel, 0.9f);
                y += line;
            }

            string say = _orders.Said.Length > 0 ? _orders.Said : busy > 0 ? $"另有 {busy} 人有任務" : string.Empty;
            MenuStyle.Word(new Rect(left, y, width, line), say, MenuStyle.RowLabel, AllegianceLight.Friend);

            Camera view = Camera.main;
            if (_orders.Marked == null || view == null)
            {
                return;
            }

            Vector3 at = view.WorldToScreenPoint(_orders.Marked.Value + Vector3.up * 0.4f);
            if (at.z > 0f)
            {
                Vector2 middle = MenuStyle.FromScreen(at);
                Color previous = GUI.color;
                GUI.color = AllegianceLight.Friend;
                GUI.DrawTexture(new Rect(middle.x - 16f, middle.y - 32f, 32f, 32f), _mark);
                GUI.color = previous;
            }
        }
    }
}
