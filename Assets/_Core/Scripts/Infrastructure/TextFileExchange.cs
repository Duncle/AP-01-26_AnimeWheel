using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using AnimeWheel.Application;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
using UnityEngine;
#endif

namespace AnimeWheel.Infrastructure
{
    internal sealed class TextFileExchange : ITextFileExchange
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void AnimeWheelPickText(string receiver, string request, string extensions);

        [DllImport("__Internal")]
        private static extern void AnimeWheelDownloadText(string name, string text, int includeBom);

        [Serializable]
        private sealed class BrowserResult
        {
            public string request;
            public string name;
            public string text;
            public string error;
            public bool cancelled;
        }

        private readonly string receiver;
        private string pendingId;
        private TaskCompletionSource<ImportedTextFile> pending;
#endif

        public TextFileExchange(string receiver)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            this.receiver = receiver;
#endif
        }

        public bool IsAvailable =>
#if UNITY_EDITOR || UNITY_WEBGL
            true;
#else
            false;
#endif

        public Task<ImportedTextFile> Pick(bool jsonOnly = false, bool txtOnly = false)
        {
#if UNITY_EDITOR
            string[] filters = jsonOnly ? new[] { "JSON", "json" } : txtOnly
                ? new[] { "TXT", "txt" } : new[] { "JSON, CSV и TXT", "json,csv,txt" };
            string path = UnityEditor.EditorUtility.OpenFilePanelWithFilters("Импорт файла", "", filters);
            return Task.FromResult(string.IsNullOrEmpty(path) ? null
                : new ImportedTextFile(Path.GetFileName(path), ListExchange.ReadUtf8(path)));
#elif UNITY_WEBGL
            pending?.TrySetResult(null);
            var completion = new TaskCompletionSource<ImportedTextFile>();
            pending = completion;
            pendingId = Guid.NewGuid().ToString("N");
            AnimeWheelPickText(receiver, pendingId, jsonOnly ? ".json" : txtOnly ? ".txt" : ".json,.csv,.txt");
            return completion.Task;
#else
            return Task.FromResult<ImportedTextFile>(null);
#endif
        }

        public bool Save(string name, string text, bool includeBom)
        {
#if UNITY_EDITOR
            string path = UnityEditor.EditorUtility.SaveFilePanel("Сохранить файл", "",
                Path.GetFileNameWithoutExtension(name), Path.GetExtension(name).TrimStart('.'));
            if (string.IsNullOrEmpty(path))
                return false;
            File.WriteAllText(path, text, new UTF8Encoding(includeBom));
            return true;
#elif UNITY_WEBGL
            AnimeWheelDownloadText(name, text, includeBom ? 1 : 0);
            return true;
#else
            return false;
#endif
        }

        public void Receive(string payload)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            BrowserResult result = JsonUtility.FromJson<BrowserResult>(payload);
            if (result == null || result.request != pendingId || pending == null)
                return;
            var completion = pending;
            pending = null;
            pendingId = null;
            if (!string.IsNullOrEmpty(result.error))
                completion.TrySetException(new IOException(result.error));
            else
                completion.TrySetResult(result.cancelled ? null : new ImportedTextFile(result.name, result.text));
#endif
        }

        public void CancelPending()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            var completion = pending;
            pending = null;
            pendingId = null;
            completion?.TrySetResult(null);
#endif
        }
    }
}
