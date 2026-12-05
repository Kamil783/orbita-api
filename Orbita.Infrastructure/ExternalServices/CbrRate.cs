using System.Globalization;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;

namespace Orbita.Infrastructure.ExternalServices;

/// <summary>
/// Запись курса из ответа CBR (https://www.cbr-xml-daily.ru/daily_utf8.xml).
/// </summary>
public sealed record CbrRate(string CharCode, string Name, int? NumCode, int Nominal, decimal RatePerNominalRub);
