using System;

namespace Earth.Contracts
{
    /// <summary>A contract or data-file violation. Message format: "[path] message".</summary>
    public sealed class ContractException : Exception
    {
        public ContractException(string path, string message) : base("[" + path + "] " + message)
        {
            Path = path;
        }

        public string Path { get; }
    }
}
