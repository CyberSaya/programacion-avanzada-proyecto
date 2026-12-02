using APW.Architecture.Helpers;

namespace APW.Architecture;

/// <summary>
/// Interface defining methods for RESTful operations.
/// </summary>
public interface IRestProvider
{
	/// <summary>
	/// Deletes a resource asynchronously.
	/// </summary>
	/// <param name="endpoint">The endpoint for the DELETE request.</param>
	/// <param name="id">The ID of the resource to delete.</param>
	/// <returns>A task that represents the asynchronous operation, containing the response as a string.</returns>
	Task<string> DeleteAsync(string endpoint, string id);

	/// <summary>
	/// Retrieves a resource asynchronously.
	/// </summary>
	/// <param name="endpoint">The endpoint for the GET request.</param>
	/// <param name="id">The ID of the resource to retrieve. Can be null if not applicable.</param>
	/// <returns>A task that represents the asynchronous operation, containing the response as a string.</returns>
	Task<string> GetAsync(string endpoint, string? id);

	/// <summary>
	/// Creates a resource asynchronously.
	/// </summary>
	/// <param name="endpoint">The endpoint for the POST request.</param>
	/// <param name="content">The content to send in the request body.</param>
	/// <returns>A task that represents the asynchronous operation, containing the response as a string.</returns>
	Task<string> PostAsync(string endpoint, string content);

	/// <summary>
	/// Updates a resource asynchronously.
	/// </summary>
	/// <param name="endpoint">The endpoint for the PUT request.</param>
	/// <param name="requestUri">The URI of the resource to update.</param>
	/// <param name="content">The content to send in the request body.</param>
	/// <returns>A task that represents the asynchronous operation, containing the response as a string.</returns>
	Task<string> PutAsync(string endpoint, string id, string content);
}

/// <summary>
/// Implementation of the IRestProvider interface, providing methods for RESTful operations.
/// Uses IHttpClientFactory (named client <see cref="HttpClientName"/>) instead of creating a new
/// HttpClient per call, which avoids socket exhaustion and lets Program.cs configure headers
/// (Accept, X-Api-Key) and timeout in a single place.
/// </summary>
public class RestProvider(IHttpClientFactory httpClientFactory) : IRestProvider
{
	/// <summary>Name of the HttpClient registered with <c>AddRestProvider</c>.</summary>
	public const string HttpClientName = "PAW.RestProvider";

	private HttpClient Client => httpClientFactory.CreateClient(HttpClientName);

	/// <summary>Same rule as the original version (BaseAddress = endpoint, request = id): the id is resolved relative to the endpoint.</summary>
	private static Uri BuildUri(string endpoint, string? id) =>
		string.IsNullOrEmpty(id) ? new Uri(endpoint) : new Uri(new Uri(endpoint), id);

	/// <summary>
	/// Retrieves a resource asynchronously.
	/// </summary>
	public async Task<string> GetAsync(string endpoint, string? id)
	{
		try
		{
			var response = await Client.GetAsync(BuildUri(endpoint, id));
			return await RestProviderHelpers.GetResponse(response);
		}
		catch (RestProviderException)
		{
			throw; // ya trae el status y el detalle de la API
		}
		catch (Exception ex)
		{
			throw RestProviderHelpers.ThrowError(endpoint, ex);
		}
	}

	/// <summary>
	/// Creates a resource asynchronously.
	/// </summary>
	public async Task<string> PostAsync(string endpoint, string content)
	{
		try
		{
			var response = await Client.PostAsync(BuildUri(endpoint, null), RestProviderHelpers.CreateContent(content));
			return await RestProviderHelpers.GetResponse(response);
		}
		catch (RestProviderException)
		{
			throw;
		}
		catch (Exception ex)
		{
			throw RestProviderHelpers.ThrowError(endpoint, ex);
		}
	}

	/// <summary>
	/// Updates a resource asynchronously.
	/// </summary>
	public async Task<string> PutAsync(string endpoint, string id, string content)
	{
		try
		{
			var response = await Client.PutAsync(BuildUri(endpoint, id), RestProviderHelpers.CreateContent(content));
			return await RestProviderHelpers.GetResponse(response);
		}
		catch (RestProviderException)
		{
			throw;
		}
		catch (Exception ex)
		{
			throw RestProviderHelpers.ThrowError(endpoint, ex);
		}
	}

	/// <summary>
	/// Deletes a resource asynchronously.
	/// </summary>
	public async Task<string> DeleteAsync(string endpoint, string id)
	{
		try
		{
			var response = await Client.DeleteAsync(BuildUri(endpoint, id));
			return await RestProviderHelpers.GetResponse(response);
		}
		catch (RestProviderException)
		{
			throw;
		}
		catch (Exception ex)
		{
			throw RestProviderHelpers.ThrowError(endpoint, ex);
		}
	}
}
