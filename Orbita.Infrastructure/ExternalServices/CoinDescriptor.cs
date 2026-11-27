using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;

namespace Orbita.Infrastructure.ExternalServices;

/// <summary>
/// Описание поддерживаемой монеты: тикер для нашей БД, ID на CoinGecko, human-readable name.
/// </summary>
public sealed record CoinDescriptor(string Ticker, string CoinGeckoId, string Name);
