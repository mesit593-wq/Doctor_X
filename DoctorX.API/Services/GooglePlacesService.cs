using System.Net.Http.Json;
using System.Text.Json;
using DoctorX.API.Configuration;
using DoctorX.Shared.DTOs;
using Microsoft.Extensions.Options;

namespace DoctorX.API.Services;

public sealed class GooglePlacesService
{
    private readonly HttpClient _http;
    private readonly ExternalServicesSettings _settings;

    public GooglePlacesService(HttpClient http, IOptions<ExternalServicesSettings> options)
    {
        _http = http;
        _settings = options.Value;
    }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_settings.GoogleMapsApiKey) &&
        !_settings.GoogleMapsApiKey.StartsWith("REPLACE_", StringComparison.OrdinalIgnoreCase);

    public async Task<IReadOnlyList<HealthcareFacilityDto>> SearchFacilitiesAsync(string city, string facilityType, CancellationToken ct = default)
    {
        if (!IsConfigured)
        {
            return [];
        }

        var typePart = string.Equals(facilityType, "All", StringComparison.OrdinalIgnoreCase) ? "hospital clinic pharmacy" : facilityType;
        var query = Uri.EscapeDataString($"{typePart} in {city}, Ethiopia");
        var url = $"https://maps.googleapis.com/maps/api/place/textsearch/json?query={query}&key={Uri.EscapeDataString(_settings.GoogleMapsApiKey)}";

        try
        {
            var json = await _http.GetFromJsonAsync<JsonElement>(url, ct);
            if (!json.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            var list = new List<HealthcareFacilityDto>();
            foreach (var item in results.EnumerateArray().Take(15))
            {
                var name = item.GetProperty("name").GetString() ?? "Healthcare Facility";
                var addr = item.TryGetProperty("formatted_address", out var fa) ? fa.GetString() ?? "Address unavailable" : "Address unavailable";
                double? lat = null;
                double? lng = null;
                if (item.TryGetProperty("geometry", out var geom) && geom.TryGetProperty("location", out var loc))
                {
                    lat = loc.GetProperty("lat").GetDouble();
                    lng = loc.GetProperty("lng").GetDouble();
                }

                list.Add(new HealthcareFacilityDto(
                    Guid.NewGuid(),
                    name,
                    facilityType == "All" ? "Healthcare Facility" : facilityType,
                    city,
                    "Ethiopia",
                    addr,
                    lat,
                    lng,
                    null, // Place Details call required for phone/hours; never invent
                    null,
                    false,
                    true,
                    ["Verified via Google Maps Places"]));
            }
            return list;
        }
        catch
        {
            return [];
        }
    }
}
