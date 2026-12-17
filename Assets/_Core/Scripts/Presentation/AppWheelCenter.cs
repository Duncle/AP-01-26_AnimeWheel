#if UNITY_WEBGL && !UNITY_EDITOR
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.UIElements;

namespace AnimeWheel.Presentation
{
    internal sealed partial class AnimeWheelUi
    {
        [DllImport("__Internal")]
        private static extern void AnimeWheelPlaceHub(float x, float y, float diameter, float bottom, int count, string colors);

        [DllImport("__Internal")]
        private static extern void AnimeWheelHideHub();

        // Browser GIF playback follows the stationary rim, not the spinning sectors.
        private void AttachWheelCenter(WheelGraphic graphic, VisualElement slot, int count)
        {
            string colors = string.Join(",", Enumerable.Range(0, AppThemes.Labels.Length).Select(themes.ColorHex));
            Rect previous = default;
            void UpdateHub()
            {
                if (graphic.panel == null)
                    return;
                var screen = graphic.panel.visualTree.worldBound;
                var bounds = graphic.worldBound;
                var center = bounds.center;
                float diameter = (Mathf.Min(bounds.width, bounds.height) - 30f) * WheelGraphic.HubRatio - 3f;
                if (menuOpen || choicePopup != null || !overlay.ClassListContains("hidden") ||
                    !(diameter > 0 && screen.width > 0 && screen.height > 0) || !slot.worldBound.Contains(center))
                {
                    if (previous != default)
                        AnimeWheelHideHub();
                    previous = default;
                    return;
                }

                var placement = new Rect(center.x / screen.width, center.y / screen.height,
                    diameter / screen.width, slot.worldBound.yMax / screen.height);
                if (placement == previous)
                    return;
                previous = placement;
                AnimeWheelPlaceHub(placement.x, placement.y, placement.width, placement.height, count, colors);
            }
            graphic.RegisterCallback<GeometryChangedEvent>(_ => UpdateHub());
            graphic.RegisterCallback<DetachFromPanelEvent>(_ => AnimeWheelHideHub());
            graphic.schedule.Execute(UpdateHub).Every(80);
        }
    }
}
#endif
