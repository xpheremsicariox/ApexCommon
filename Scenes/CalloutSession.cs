using System;
using System.IO;
using System.Text;
using Rage;

namespace ApexCommon
{
    /// <summary>Stages of a single callout.</summary>
    public enum CalloutStage
    {
        /// <summary>The callout was accepted.</summary>
        Started,
        /// <summary>The callout's status changed.</summary>
        Updated,
        /// <summary>The callout finished normally.</summary>
        Completed,
        /// <summary>The callout was cancelled or disposed early.</summary>
        Cancelled
    }

    /// <summary>An immutable notification. The ID stays the same across all stages.</summary>
    public sealed class CalloutEvent
    {
        /// <summary>Session identifier.</summary>
        public Guid Id { get; }
        /// <summary>Publishing plugin.</summary>
        public string Plugin { get; }
        /// <summary>Callout name.</summary>
        public string Name { get; }
        /// <summary>Original scene position.</summary>
        public Vector3 Position { get; }
        /// <summary>Lifecycle stage.</summary>
        public CalloutStage Stage { get; }
        /// <summary>Short, human-readable status.</summary>
        public string Message { get; }

        internal CalloutEvent(Guid id, string plugin, string name, Vector3 position, CalloutStage stage, string message)
        {
            Id = id;
            Plugin = plugin;
            Name = name;
            Position = position;
            Stage = stage;
            Message = message;
        }
    }

    /// <summary>Publish lifecycle events from one game fiber. Dispose in a finally block or on scene end.</summary>
    public sealed class CalloutSession : IDisposable
    {
        private readonly Guid id = Guid.NewGuid();
        private readonly string plugin, name;
        private readonly Vector3 position;
        private bool ended;

        /// <summary>Scene resources released on completion, cancellation or disposal.</summary>
        public SceneCleanup Cleanup { get; } = new SceneCleanup();

        /// <summary>Starts a callout. Plugin and name can each contain up to 80 characters.</summary>
        public CalloutSession(string plugin, string name, Vector3 position)
        {
            if (string.IsNullOrWhiteSpace(plugin) || plugin.Length > 80) throw new ArgumentException(nameof(plugin));
            if (string.IsNullOrWhiteSpace(name) || name.Length > 80) throw new ArgumentException(nameof(name));
            this.plugin = plugin;
            this.name = name;
            this.position = position;
            Publish(CalloutStage.Started, "");
        }

        /// <summary>Publishes an update while active. Messages are limited to 400 characters.</summary>
        public void Update(string message) => Publish(CalloutStage.Updated, message);
        /// <summary>Finishes normally once.</summary>
        public void Complete(string message = "") => End(CalloutStage.Completed, message);
        /// <summary>Cancels once.</summary>
        public void Cancel(string message = "") => End(CalloutStage.Cancelled, message);
        /// <summary>Cancels an unfinished callout.</summary>
        public void Dispose() => Cancel();

        private void End(CalloutStage stage, string message)
        {
            if (ended) return;
            try { Publish(stage, message); }
            finally { ended = true; Cleanup.Dispose(); }
        }

        private void Publish(CalloutStage stage, string message)
        {
            if (ended) return;
            message = message ?? "";
            if (message.Length > 400) message = message.Substring(0, 400);
            var item = new CalloutEvent(id, plugin, name, position, stage, message);
            SafeExecution.TryInvoke("Callout.Publish", () => CalloutFeed.Write(item));
        }
    }

    /// <summary>One cursor per consumer across GTA plugin domains. Poll regularly on the consumer's game fiber.</summary>
    public sealed class CalloutFeed
    {
        // A sequence counter followed by 64 fixed slots. Even at three UTF-8 bytes per
        // UTF-16 code unit the bounded fields and binary header fit in one slot.
        private const int Count = 64, Size = 2048;
        private static readonly SessionChannel Channel = new SessionChannel("Callouts", 8 + Count * Size);
        private long cursor;

        /// <summary>Receives events on the calling fiber when Poll runs.</summary>
        public event Action<CalloutEvent> Received;

        /// <summary>By default only future notifications are delivered.</summary>
        public CalloutFeed(bool replayRecent = false)
        {
            if (!replayRecent)
            {
                if (!Channel.Enter(100)) throw new TimeoutException("Callout feed is busy.");
                try { cursor = Channel.View.ReadInt64(0); }
                finally { Channel.Exit(); }
            }
        }

        internal static void Write(CalloutEvent item)
        {
            byte[] data;
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, Encoding.UTF8))
            {
                writer.Write(item.Id.ToByteArray());
                writer.Write((byte)item.Stage);
                writer.Write(item.Position.X);
                writer.Write(item.Position.Y);
                writer.Write(item.Position.Z);
                writer.Write(item.Plugin);
                writer.Write(item.Name);
                writer.Write(item.Message);
                data = stream.ToArray();
            }

            if (!Channel.Enter(100)) throw new TimeoutException("Callout feed is busy.");
            try
            {
                long next = Channel.View.ReadInt64(0);
                long offset = 8 + (next % Count) * Size;
                Channel.View.Write(offset, data.Length);
                Channel.View.WriteArray(offset + 4, data, 0, data.Length);
                Channel.View.Write(0, next + 1);
            }
            finally { Channel.Exit(); }
        }

        /// <summary>Delivers pending events in order, retaining up to the most recent 64 across the suite.</summary>
        public void Poll()
        {
            for (int i = 0; i < Count; i++)
            {
                byte[] data;
                if (!Channel.Enter(0)) return;
                try
                {
                    long end = Channel.View.ReadInt64(0);
                    if (cursor >= end) return;
                    cursor = Math.Max(cursor, end - Count);
                    long offset = 8 + (cursor++ % Count) * Size;
                    int length = Channel.View.ReadInt32(offset);
                    if (length < 32 || length > Size - 4) continue;
                    data = new byte[length];
                    Channel.View.ReadArray(offset + 4, data, 0, length);
                }
                finally { Channel.Exit(); }

                using (var reader = new BinaryReader(new MemoryStream(data)))
                {
                    Guid id = new Guid(reader.ReadBytes(16));
                    var stage = (CalloutStage)reader.ReadByte();
                    var position = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    var item = new CalloutEvent(id, reader.ReadString(), reader.ReadString(), position, stage, reader.ReadString());
                    var handlers = Received;
                    if (handlers == null) continue;
                    foreach (Action<CalloutEvent> handler in handlers.GetInvocationList())
                        SafeExecution.TryInvoke("Callout.Receive", () => handler(item));
                }
            }
        }
    }
}
