using System.Text;

namespace APW.Architecture.Helpers;

/// <summary>
/// Provides helper methods for creating and managing HTTP requests.
/// </summary>
internal static class RestProviderHelpers
{
	/// <summary>
	/// Creates a <see cref="StringContent"/> object for the specified content.
	/// </summary>
	/// <param name="content">The content to be sent in the HTTP request body.</param>
	/// <returns>A <see cref="StringContent"/> object with the specified content.</returns>
	internal static StringContent CreateContent(string content) => new(content, Encoding.UTF8, "application/json");

	/// <summary>
	/// Reads the response from an HTTP request and ensures the response was successful.
	/// </summary>
	/// <param name="response">The <see cref="HttpResponseMessage"/> to read the content from.</param>
	/// <returns>A task that represents the asynchronous operation, containing the response content as a string.</returns>
	/// <exception cref="RestProviderException">Thrown if the response indicates a failure (keeps status code and body).</exception>
	internal static async Task<string> GetResponse(HttpResponseMessage response)
	{
		var body = await response.Content.ReadAsStringAsync();
		if (!response.IsSuccessStatusCode)
			throw new RestProviderException((int)response.StatusCode, body);
		return body;
	}

	/// <summary>
	/// Creates an <see cref="ApplicationException"/> with details about an error occurring during data retrieval.
	/// </summary>
	/// <param name="endpoint">The endpoint where the error occurred.</param>
	/// <param name="ex">The original exception.</param>
	/// <returns>An <see cref="ApplicationException"/> describing the error.</returns>
	internal static Exception ThrowError(string endpoint, Exception ex) => new ApplicationException($"Error getting data from {endpoint}", ex);
}
