namespace Ankilingo.Models.Scheduling;

public enum ProgressState
{
    UNTOUCHED,
    NEW,
    BACKLOG
}

public enum ProgressUpdate
{
    RESET,
    KEEP,
    INCREASE,
    STRONG_INCREASE
}

public record Progress(ProgressState State, int ProgressLevel)
{
    public static Progress Create()
    {
        return new Progress(ProgressState.UNTOUCHED, 0);
    }
}