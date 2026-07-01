public class AudioException : Exception
{
    public int StatusCode { get; }

    public AudioException(string message, int statusCode = StatusCodes.Status400BadRequest) : base(message)
    {
        StatusCode = statusCode;
    }
}
