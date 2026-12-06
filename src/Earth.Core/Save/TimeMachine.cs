using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using Earth.Contracts;
using Earth.Contracts.Interventions;
using Earth.Contracts.Save;
using Earth.Core.World;

namespace Earth.Core.Save
{
    /// <summary>
    /// The time machine: a tree of checkpoints (design §10). Each checkpoint stores the whole world state as
    /// compact, gzip-compressed JSON (about a twentieth of the indented text), so restoring is exact, including random streams, causal log and rail progress. Going back and
    /// choosing differently simply creates a new child of the same parent: a new branch.
    /// Persisting the stored JSON to disk is the integration layer's job.
    /// </summary>
    public sealed class TimeMachine
    {
        private const string Path = "TimeMachine";

        private readonly Dictionary<string, byte[]> _states = new Dictionary<string, byte[]>(StringComparer.Ordinal);

        public TimeMachine(long seed)
        {
            Save = new SaveGame { FormatVersion = 1, Seed = seed };
        }

        public SaveGame Save { get; }

        public string Create(SimWorld world, CheckpointKind kind, string? parentId, IEnumerable<Intervention>? interventionsSince = null)
        {
            if (parentId == null)
            {
                if (Save.Checkpoints.Count > 0)
                {
                    throw new ContractException(Path, "a root checkpoint already exists; give the new checkpoint a parent");
                }
            }
            else if (!_states.ContainsKey(parentId))
            {
                throw new ContractException(Path, "unknown parent checkpoint '" + parentId + "'");
            }

            var id = "cp-" + (Save.Checkpoints.Count + 1).ToString("D4", CultureInfo.InvariantCulture);
            var checkpoint = new Checkpoint
            {
                Id = id,
                ParentId = parentId,
                Time = world.Year,
                Kind = kind,
                StateRef = id,
            };
            if (interventionsSince != null)
            {
                checkpoint.InterventionsSince.AddRange(interventionsSince);
            }

            _states[id] = Pack(JsonContracts.SaveCompact(world.ToState()));
            Save.Checkpoints.Add(checkpoint);
            Save.ActiveCheckpointId = id;
            SaveGameValidator.Validate(Save);
            return id;
        }

        /// <summary>A brand-new world equal to the one stored at the checkpoint.</summary>
        public SimWorld Restore(string checkpointId)
        {
            var world = World(checkpointId);
            Save.ActiveCheckpointId = checkpointId;
            return world;
        }

        /// <summary>Like <see cref="Restore"/> but leaves the active checkpoint alone (a shadow world reads it without moving the player).</summary>
        public SimWorld World(string checkpointId)
        {
            return SimWorld.FromState(JsonContracts.Load<WorldState>(StateJson(checkpointId), "checkpoint " + checkpointId));
        }

        public string StateJson(string checkpointId)
        {
            return Unpack(Stored(checkpointId));
        }

        /// <summary>Bytes the checkpoint takes in memory.</summary>
        public int StoredBytes(string checkpointId)
        {
            return Stored(checkpointId).Length;
        }

        private byte[] Stored(string checkpointId)
        {
            if (!_states.TryGetValue(checkpointId, out var bytes))
            {
                throw new ContractException(Path, "unknown checkpoint '" + checkpointId + "'");
            }

            return bytes;
        }

        private static byte[] Pack(string json)
        {
            var raw = Encoding.UTF8.GetBytes(json);
            using var packed = new MemoryStream();
            using (var gzip = new GZipStream(packed, CompressionLevel.Fastest, true))
            {
                gzip.Write(raw, 0, raw.Length);
            }

            return packed.ToArray();
        }

        private static string Unpack(byte[] bytes)
        {
            using var gzip = new GZipStream(new MemoryStream(bytes), CompressionMode.Decompress);
            using var text = new StreamReader(gzip, Encoding.UTF8);
            return text.ReadToEnd();
        }
    }
}
