using System.Collections.Generic;

namespace Earth.Contracts.Save
{
    public static class SaveGameValidator
    {
        private const string Path = "SaveGame";

        /// <summary>The checkpoints must form one tree: a single root, existing parents, no cycles, and an existing active node.</summary>
        public static void Validate(SaveGame s)
        {
            var byId = new Dictionary<string, Checkpoint>();
            foreach (var c in s.Checkpoints)
            {
                if (byId.ContainsKey(c.Id))
                {
                    throw new ContractException(Path, "duplicate checkpoint id '" + c.Id + "'");
                }

                byId[c.Id] = c;
            }

            var roots = 0;
            foreach (var c in s.Checkpoints)
            {
                if (c.ParentId == null)
                {
                    roots++;
                }
                else if (!byId.ContainsKey(c.ParentId))
                {
                    throw new ContractException(Path, "checkpoint '" + c.Id + "' has unknown parent '" + c.ParentId + "'");
                }
            }

            if (roots != 1)
            {
                throw new ContractException(Path, "expected exactly one root checkpoint, found " + roots);
            }

            foreach (var c in s.Checkpoints)
            {
                var steps = 0;
                var current = c;
                while (current.ParentId != null)
                {
                    current = byId[current.ParentId];
                    steps++;
                    if (steps > byId.Count)
                    {
                        throw new ContractException(Path, "cycle in the parent chain of checkpoint '" + c.Id + "'");
                    }
                }
            }

            if (!byId.ContainsKey(s.ActiveCheckpointId))
            {
                throw new ContractException(Path, "active checkpoint '" + s.ActiveCheckpointId + "' does not exist");
            }
        }
    }
}
