using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;

namespace Orbita.Infrastructure.ExternalServices;

/// <summary>
/// Курс крипты к рублю на конкретный момент.
/// </summary>
public sealed record CryptoRate(string Ticker, string Name, decimal RatePerUnitRub);
