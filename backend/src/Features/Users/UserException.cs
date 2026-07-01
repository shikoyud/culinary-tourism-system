public class UserException : Exception
{
    public int StatusCode { get; }

    public UserException(string message, int statusCode = StatusCodes.Status400BadRequest) : base(message)
    {
        StatusCode = statusCode;
    }
}
