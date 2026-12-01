namespace Unwalked.Application.Errors;

public sealed class ServiceUnavailableException(string message) : Exception(message);
