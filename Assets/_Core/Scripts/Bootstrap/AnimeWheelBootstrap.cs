using AnimeWheel.Presentation;
using UnityEngine;
using UnityEngine.UIElements;

namespace AnimeWheel.Bootstrap
{
    [RequireComponent(typeof(UIDocument))]
    [DefaultExecutionOrder(50)]
    public sealed class AnimeWheelBootstrap : MonoBehaviour
    {
        private AnimeWheelUi ui;

        private void OnEnable()
        {
            ui = new AnimeWheelUi(GetComponent<UIDocument>().rootVisualElement);
        }

        private void OnDisable()
        {
            ui?.Dispose();
            ui = null;
        }
    }
}
