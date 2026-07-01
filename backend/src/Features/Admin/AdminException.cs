public class AdminException : Exception
{
    public int StatusCode { get; }

    public AdminException(string message, int statusCode = StatusCodes.Status400BadRequest) : base(message)
    {
        StatusCode = statusCode;
    }
}
