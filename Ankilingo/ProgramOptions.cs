using System;
using System.Linq;

namespace Ankilingo;

public sealed class ProgramOptions
{
    public bool Debug { get; init; }

    public static ProgramOptions Parse(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        return new ProgramOptions
        {
            Debug = args.Any(arg =>
                string.Equals(arg, "--debug", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(arg, "-d", StringComparison.OrdinalIgnoreCase)),
        };
    }
}
