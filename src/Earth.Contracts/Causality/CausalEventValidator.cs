using System;

namespace Earth.Contracts.Causality
{
    public static class CausalEventValidator
    {
        private const string Path = "CausalEvent";

        public static void Validate(CausalEvent e, Func<string, CausalEvent?> lookup)
        {
            foreach (var input in e.TopInputs)
            {
                if (double.IsNaN(input.Contribution) || double.IsInfinity(input.Contribution))
                {
                    throw Fail(e, "contribution of input '" + input.Name + "' must be a finite number, got " + input.Contribution);
                }
            }

            foreach (var causeId in e.CauseIds)
            {
                if (causeId == e.Id)
                {
                    throw Fail(e, "an event cannot be its own cause");
                }

                var cause = lookup(causeId);
                if (cause == null)
                {
                    throw Fail(e, "cause '" + causeId + "' does not exist");
                }

                if (cause.Time > e.Time)
                {
                    throw Fail(e, "cause '" + causeId + "' (time " + cause.Time + ") is later than the event (time " + e.Time + ")");
                }
            }
        }

        private static ContractException Fail(CausalEvent e, string message)
        {
            return new ContractException(Path, "event '" + e.Id + "': " + message);
        }
    }
}
