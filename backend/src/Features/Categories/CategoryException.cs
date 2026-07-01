public class CategoryException : Exception
{
    public int StatusCode { get; }

    public CategoryException(string message, int statusCode = StatusCodes.Status400BadRequest) : base(message)
    {
        StatusCode = statusCode;
    }
}
