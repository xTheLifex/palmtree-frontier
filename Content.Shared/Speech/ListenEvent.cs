namespace Content.Shared.Speech;

public sealed class ListenEvent : EntityEventArgs
{
    public readonly string Message;

    /// <summary>
    ///     Palmtree: the original message with IC formatting delimiters intact, when available.
    ///     Consumers that re-transmit speech through a chat wrapper (radio, telephone) should use
    ///     this; consumers that display or store text should use <see cref="Message"/>.
    /// </summary>
    public readonly string? RawMessage;

    public readonly EntityUid Source;

    public ListenEvent(string message, EntityUid source, string? rawMessage = null)
    {
        Message = message;
        Source = source;
        RawMessage = rawMessage;
    }
}

public sealed class ListenAttemptEvent : CancellableEntityEventArgs
{
    public readonly EntityUid Source;

    public ListenAttemptEvent(EntityUid source)
    {
        Source = source;
    }
}
