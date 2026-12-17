#if UNITY_WEBGL && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace AnimeWheel.Infrastructure
{
    // Audio stays in the browser. Only playlist metadata and player commands cross the Wasm boundary.
    internal sealed class WebMusicLibrary : IDisposable
    {
        [DllImport("__Internal")] private static extern void AnimeWheelAudioCommand(string action, string id, float value);
        [DllImport("__Internal")] private static extern string AnimeWheelAudioChanges();
        [DllImport("__Internal")] private static extern float AnimeWheelAudioPosition();

        [Serializable]
        private sealed class State
        {
            public List<MusicTrack> Tracks = new();
            public string Selected = "";
            public string Message = "";
            public float Volume = 70;
            public float Megabytes = 0;
            public bool Shuffle = false;
            public bool Playing = false;
            public bool Busy = false;
            public bool Folders = false;
        }

        private State state = new();
        public IReadOnlyList<MusicTrack> Tracks => state.Tracks;
        public MusicTrack Current => Tracks.FirstOrDefault(track => track.Id == state.Selected);
        public bool Shuffle => state.Shuffle;
        public void ToggleShuffle() => Command("shuffle");
        public bool Playing => state.Playing;
        public float Volume => state.Volume;
        public float Position => AnimeWheelAudioPosition();
        public bool Busy => state.Busy;
        public bool Folders => state.Folders;
        public float Megabytes => state.Megabytes;
        public string Message => state.Message;

        public WebMusicLibrary() => Command("init");

        public bool Refresh()
        {
            string json = AnimeWheelAudioChanges();
            if (string.IsNullOrEmpty(json))
                return false;
            state = JsonUtility.FromJson<State>(json);
            return true;
        }

        public void Command(string action) => AnimeWheelAudioCommand(action, "", 0);
        public void Save() => Command("save");
        public void Dispose() => Command("dispose");
        public void Pause() => Command("pause");
        public void Seek(float time) => AnimeWheelAudioCommand("seek", "", time);
        public void SetVolume(float volume) => AnimeWheelAudioCommand("volume", "", volume);
        public void Move(MusicTrack track, int index) => AnimeWheelAudioCommand("move", track.Id, index);
        public void Remove(MusicTrack track) => AnimeWheelAudioCommand("remove", track.Id, 0);

        public Task Play(MusicTrack track, bool startOver, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            AnimeWheelAudioCommand("play", track.Id, startOver ? 1 : 0);
            return Task.CompletedTask;
        }
    }
}
#endif
