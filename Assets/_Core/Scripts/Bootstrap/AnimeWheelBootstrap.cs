using AnimeWheel.Infrastructure;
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
        private TextFileExchange files;

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void AnimeWheelMenuReady();

        private System.Collections.IEnumerator Start()
        {
            yield return new WaitForEndOfFrame();
            AnimeWheelMenuReady();
        }
#endif

        private void OnEnable()
        {
            files = new TextFileExchange(gameObject.name);
            ui = new AnimeWheelUi(GetComponent<UIDocument>().rootVisualElement, files);
        }

        private void OnDisable()
        {
            ui?.Dispose();
            ui = null;
            files?.CancelPending();
            files = null;
        }

        [UnityEngine.Scripting.Preserve]
        public void OnTextFilePicked(string payload) => files?.Receive(payload);
    }
}
