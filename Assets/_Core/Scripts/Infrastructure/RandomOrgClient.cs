using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AnimeWheel.Application;
using AnimeWheel.Domain;
using UnityEngine.Networking;

namespace AnimeWheel.Infrastructure
{
    internal sealed class RandomOrgClient : IWheelSessionRandom
    {
        public const int BlockSize = 512;
        private const string BaseUrl = "https://www.random.org/";
        private readonly Func<string, CancellationToken, Task<string>> request;
        private readonly SemaphoreSlim gate = new(1, 1);
        private readonly Dictionary<string, int[]> blocks = new();
        private DateTime quotaRetryUtc;
        private long? estimatedBits;

        private sealed class MissingBlock : Exception
        {
            public int Index;
        }

        public RandomOrgClient(Func<string, CancellationToken, Task<string>> request = null)
        {
            this.request = request ?? Read;
        }

        public async Task CheckQuota(CancellationToken cancellation)
        {
            if (DateTime.UtcNow < quotaRetryUtc)
                throw new IOException("Квота RANDOM.ORG исчерпана. Повторите проверку позже.");
            string body = await Request(BaseUrl + "quota/?format=plain", cancellation);
            if (!long.TryParse(body.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long quota))
                throw new IOException("RANDOM.ORG вернул неизвестный статус квоты.");
            if (quota < 0)
            {
                quotaRetryUtc = DateTime.UtcNow.AddMinutes(10);
                throw new IOException("Квота RANDOM.ORG исчерпана. Повторите проверку позже.");
            }
            estimatedBits = quota;
        }

        public async Task Generate(WheelSession session, Action<Func<int>, int> generate, CancellationToken cancellation)
        {
            if (session.ExternalRequested && string.IsNullOrEmpty(session.RandomFailure))
            {
                try
                {
                    while (true)
                    {
                        cancellation.ThrowIfCancellationRequested();
                        int cursor = session.ExternalCursor;
                        int currentBlock = -1;
                        int[] values = null;
                        try
                        {
                            int Word()
                            {
                                int index = cursor / BlockSize;
                                if (index != currentBlock)
                                {
                                    if (!blocks.TryGetValue(WheelAudit.BatchId(session, index), out values))
                                        throw new MissingBlock { Index = index };
                                    currentBlock = index;
                                }
                                return values[cursor++ % BlockSize];
                            }
                            generate(Word, session.ExternalCursor);
                            session.ExternalCursor = cursor;
                            return;
                        }
                        catch (MissingBlock missing)
                        {
                            await Block(session, missing.Index, cancellation);
                        }
                    }
                }
                catch (Exception exception) when (exception is IOException or OperationCanceledException)
                {
                    session.RandomFailure = exception is OperationCanceledException
                        ? "Выбран локальный источник." : exception.Message;
                }
            }
            generate(null, -1);
        }

        public async Task<bool> Verify(WheelSession session, CancellationToken cancellation)
        {
            var checkedBlocks = new Dictionary<int, int[]>();
            foreach (var item in WheelAudit.ExternalEvents(session))
            {
                for (int i = 0; i < item.words.Count; i++)
                {
                    int position = item.offset + i;
                    int index = position / BlockSize;
                    if (!checkedBlocks.TryGetValue(index, out int[] block))
                    {
                        block = await Block(session, index, cancellation, true);
                        checkedBlocks.Add(index, block);
                    }
                    if (item.words[i] != block[position % BlockSize])
                        return false;
                }
            }
            return true;
        }

        private async Task<int[]> Block(WheelSession session, int index, CancellationToken cancellation, bool refresh = false)
        {
            string id = WheelAudit.BatchId(session, index);
            if (!refresh && blocks.TryGetValue(id, out int[] cached))
                return cached;
            if (DateTime.UtcNow < quotaRetryUtc || estimatedBits < 0)
                await CheckQuota(cancellation);
            string body = await Request(BlockUrl(id), cancellation);
            if (estimatedBits.HasValue)
                estimatedBits -= BlockSize * 16;
            string[] lines = body.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length != BlockSize)
                throw new IOException("RANDOM.ORG вернул неполный блок чисел.");
            var result = new int[BlockSize];
            for (int i = 0; i < result.Length; i++)
            {
                if (!ushort.TryParse(lines[i], NumberStyles.None, CultureInfo.InvariantCulture, out ushort word))
                    throw new IOException("RANDOM.ORG вернул неверное случайное число.");
                result[i] = word;
            }
            if (!refresh)
                blocks[id] = result;
            return result;
        }

        public static string BlockUrl(string id) => BaseUrl +
            "integers/?num=512&min=0&max=65535&col=1&base=10&format=plain&rnd=id." + id;

        private async Task<string> Request(string url, CancellationToken cancellation)
        {
            await gate.WaitAsync(cancellation);
            try
            {
                return await request(url, cancellation);
            }
            finally
            {
                gate.Release();
            }
        }

        private static async Task<string> Read(string url, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            using var query = UnityWebRequest.Get(url);
            query.timeout = 120;
            var completion = new TaskCompletionSource<bool>();
            query.SendWebRequest().completed += _ => completion.TrySetResult(true);
            using var cancel = cancellation.Register(() => { query.Abort(); completion.TrySetCanceled(); });
            await completion.Task;
            if (query.result != UnityWebRequest.Result.Success)
                throw new IOException("RANDOM.ORG недоступен. " + query.error);
            return query.downloadHandler.text;
        }
    }
}
