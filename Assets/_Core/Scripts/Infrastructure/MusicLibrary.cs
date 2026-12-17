using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace AnimeWheel.Infrastructure
{
    [Serializable]
    internal sealed class MusicTrack
    {
        public string Id;
        public string Title;
        public string Extension;
        public float Duration;
    }

    internal sealed class MusicLibrary : IDisposable
    {
        private const string Key = "AnimeWheel.Music.v1";
        private readonly string directory = Path.Combine(UnityEngine.Application.persistentDataPath, "music");
        private readonly GameObject host;
        private readonly AudioSource source;
        private readonly Playlist playlist;
        private int selection;
        private bool disposed;

        [Serializable]
        private sealed class Playlist
        {
            public List<MusicTrack> Tracks = new();
            public string Selected;
            public bool Shuffle;
            public float Volume = 70;
            public float Position;
        }

        public MusicLibrary()
        {
            host = new GameObject("The Колесо · Музыка", typeof(AudioSource));
            if (UnityEngine.Object.FindAnyObjectByType<AudioListener>() == null)
                host.AddComponent<AudioListener>();
            source = host.GetComponent<AudioSource>();
            source.playOnAwake = false;
            string json = PlayerPrefs.GetString(Key, "");
            if (json.Length != 0)
            {
                try { playlist = JsonUtility.FromJson<Playlist>(json); }
                catch (ArgumentException) { }
            }
            playlist ??= new Playlist();
            playlist.Tracks ??= new List<MusicTrack>();
            playlist.Tracks.RemoveAll(track => track == null || !Guid.TryParseExact(track.Id, "N", out _) ||
                AudioFormat(track.Extension) == AudioType.UNKNOWN || string.IsNullOrWhiteSpace(track.Title));
            source.volume = Volume / 100f;
        }

        public IReadOnlyList<MusicTrack> Tracks => playlist.Tracks;
        public MusicTrack Current => playlist.Tracks.Find(track => track.Id == playlist.Selected) ?? playlist.Tracks.FirstOrDefault();
        private readonly List<MusicTrack> queue = new();
        private readonly System.Random random = new();
        public bool Shuffle => playlist.Shuffle;

        public void ToggleShuffle()
        {
            playlist.Shuffle = !Shuffle;
            queue.Clear();
            Save();
        }

        public MusicTrack Adjacent(int offset)
        {
            var order = playlist.Tracks;
            if (Shuffle)
            {
                if (queue.Count != Tracks.Count || !queue.Contains(Current))
                {
                    queue.Clear();
                    queue.Add(Current);
                    foreach (var track in Tracks)
                        if (track != Current)
                            queue.Insert(random.Next(1, queue.Count + 1), track);
                }
                order = queue;
            }
            return order[(order.IndexOf(Current) + offset + order.Count) % order.Count];
        }

        public bool Playing => source.isPlaying;
        public bool ContinueAfterEnd { get; private set; }
        public float Volume => Mathf.Clamp(playlist.Volume, 0, 100);
        public float Position => source.clip != null && source.isPlaying ? source.time : playlist.Position;

        public async Task<MusicTrack> Import(string path, CancellationToken cancellation)
        {
            string extension = Path.GetExtension(path).ToLowerInvariant();
            AudioType format = AudioFormat(extension);
            if (format == AudioType.UNKNOWN)
                throw new IOException("Поддерживаются MP3, WAV и OGG.");
            var file = new FileInfo(path);
            if (!file.Exists || file.Length == 0)
                throw new IOException("Аудиофайл пуст или недоступен.");

            AudioClip clip = await Decode(path, format, cancellation);
            float duration = clip.length;
            UnityEngine.Object.Destroy(clip);
            cancellation.ThrowIfCancellationRequested();
            if (duration <= 0)
                throw new IOException("Аудиофайл не содержит воспроизводимого звука.");

            var track = new MusicTrack
            {
                Id = Guid.NewGuid().ToString("N"), Title = Path.GetFileNameWithoutExtension(path),
                Extension = extension, Duration = duration
            };
            Directory.CreateDirectory(directory);
            File.Copy(path, FilePath(track));
            playlist.Tracks.Add(track);
            if (playlist.Tracks.Count == 1)
            {
                playlist.Selected = track.Id;
                playlist.Position = 0;
            }
            Save();
            return track;
        }

        public async Task Play(MusicTrack track, bool startOver, CancellationToken cancellation)
        {
            if (track == null)
                return;
            int request = ++selection;
            bool same = playlist.Selected == track.Id;
            if (!same || startOver)
                playlist.Position = 0;
            playlist.Selected = track.Id;
            if (!same || source.clip == null)
            {
                ClearClip();
                var clip = await Decode(FilePath(track), AudioFormat(track.Extension), cancellation);
                if (disposed || request != selection)
                {
                    UnityEngine.Object.Destroy(clip);
                    return;
                }
                source.clip = clip;
            }
            if (playlist.Position >= source.clip.length)
                playlist.Position = 0;
            source.time = Mathf.Clamp(playlist.Position, 0, Mathf.Max(0, source.clip.length - 0.02f));
            source.Play();
            ContinueAfterEnd = true;
            Save();
        }

        public void Pause()
        {
            selection++;
            playlist.Position = Position;
            ContinueAfterEnd = false;
            source.Pause();
            Save();
        }

        public void Seek(float time)
        {
            playlist.Position = Mathf.Clamp(time, 0, Mathf.Max(0, (Current?.Duration ?? 0) - 0.02f));
            if (source.clip != null)
                source.time = playlist.Position;
        }

        public void SetVolume(float volume)
        {
            playlist.Volume = Mathf.Clamp(volume, 0, 100);
            source.volume = Volume / 100f;
        }

        public void Remove(MusicTrack track)
        {
            File.Delete(FilePath(track));
            bool current = Current == track;
            queue.Clear();
            playlist.Tracks.Remove(track);
            if (current)
            {
                selection++;
                ClearClip();
                playlist.Selected = playlist.Tracks.FirstOrDefault()?.Id;
                playlist.Position = 0;
            }
            Save();
        }

        public void Move(MusicTrack track, int index)
        {
            if (index < 0 || index >= Tracks.Count || !playlist.Tracks.Contains(track)) return;
            playlist.Selected = Current.Id;
            playlist.Tracks.Remove(track);
            playlist.Tracks.Insert(index, track);
            Save();
        }

        public void Save()
        {
            if (Playing)
                playlist.Position = source.time;
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(playlist));
            PlayerPrefs.Save();
        }

        private void ClearClip()
        {
            ContinueAfterEnd = false;
            source.Stop();
            if (source.clip != null)
            {
                UnityEngine.Object.Destroy(source.clip);
                source.clip = null;
            }
        }

        private string FilePath(MusicTrack track) => Path.Combine(directory, track.Id + track.Extension);

        private static AudioType AudioFormat(string extension) => extension switch
        {
            ".mp3" => AudioType.MPEG, ".wav" => AudioType.WAV, ".ogg" => AudioType.OGGVORBIS,
            _ => AudioType.UNKNOWN
        };

        private static async Task<AudioClip> Decode(string path, AudioType format, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            using var request = UnityWebRequestMultimedia.GetAudioClip(new Uri(Path.GetFullPath(path)).AbsoluteUri, format);
            request.timeout = 20;
            var completion = new TaskCompletionSource<bool>();
            request.SendWebRequest().completed += _ => completion.TrySetResult(true);
            using var cancel = cancellation.Register(() => { request.Abort(); completion.TrySetCanceled(); });
            await completion.Task;
            if (request.result != UnityWebRequest.Result.Success)
                throw new IOException("Не удалось прочитать аудиофайл. " + request.error);
            AudioClip clip = DownloadHandlerAudioClip.GetContent(request);
            if (clip == null)
                throw new IOException("Не удалось декодировать аудиофайл.");
            return clip;
        }

        public void Dispose()
        {
            disposed = true;
            if (source != null)
            {
                Save();
                ClearClip();
            }
            if (host != null)
                UnityEngine.Object.Destroy(host);
        }
    }
}
