#region Copyright (C) 2026 Team MediaPortal
// Copyright (C) 2026 Team MediaPortal
// http://www.team-mediaportal.com
// 
// MPTagThat is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 2 of the License, or
// (at your option) any later version.
// 
// MPTagThat is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
// GNU General Public License for more details.
// 
// You should have received a copy of the GNU General Public License
// along with MPTagThat. If not, see <http://www.gnu.org/licenses/>.
#endregion

#region

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

#endregion

namespace MPTagThat.Core.ArtistInfo
{
  public class ArtistInfoResult
  {
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Area { get; set; } = string.Empty;
    public string LifeSpan { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public List<string> Tags { get; set; } = new();
    public string OfficialUrl { get; set; } = string.Empty;
    public string WikipediaUrl { get; set; } = string.Empty;
    public string MusicBrainzUrl { get; set; } = string.Empty;
  }

  public static class WikipediaMusicBrainzArtistInfo
  {
    private const string MusicBrainzArtistUrl = "https://musicbrainz.org/ws/2/artist";
    private const string WikipediaApiUrl = "https://en.wikipedia.org/w/api.php";
    private const string WikipediaSummaryUrl = "https://en.wikipedia.org/api/rest_v1/page/summary/";
    private static readonly HttpClient Client = new();

    static WikipediaMusicBrainzArtistInfo()
    {
      Client.DefaultRequestHeaders.UserAgent.ParseAdd("MPTagThat/1.0 (https://www.team-mediaportal.com)");
    }

    public static async Task<ArtistInfoResult> GetAsync(string artist, string musicBrainzArtistId = null, CancellationToken cancellationToken = default)
    {
      if (string.IsNullOrWhiteSpace(artist))
      {
        return null;
      }

      var result = new ArtistInfoResult();
      Exception musicBrainzError = null;
      Exception wikipediaError = null;

      try
      {
        await FillFromMusicBrainzAsync(result, artist, musicBrainzArtistId, cancellationToken);
      }
      catch (Exception ex)
      {
        musicBrainzError = ex;
      }

      try
      {
        await FillFromWikipediaAsync(result, artist, cancellationToken);
      }
      catch (Exception ex)
      {
        wikipediaError = ex;
      }

      var hasData = !string.IsNullOrWhiteSpace(result.Name) ||
                    !string.IsNullOrWhiteSpace(result.Type) ||
                    !string.IsNullOrWhiteSpace(result.Area) ||
                    !string.IsNullOrWhiteSpace(result.LifeSpan) ||
                    !string.IsNullOrWhiteSpace(result.Summary) ||
                    result.Tags.Count > 0;
      if (!hasData)
      {
        if (musicBrainzError != null || wikipediaError != null)
        {
          var messages = new List<string>();
          if (musicBrainzError != null)
          {
            messages.Add($"MusicBrainz: {musicBrainzError.Message}");
          }

          if (wikipediaError != null)
          {
            messages.Add($"Wikipedia: {wikipediaError.Message}");
          }

          throw new InvalidOperationException(string.Join("; ", messages));
        }

        return null;
      }

      return result;
    }

    private static async Task FillFromMusicBrainzAsync(ArtistInfoResult result, string artist, string musicBrainzArtistId, CancellationToken cancellationToken)
    {
      var escapedArtist = artist.Replace("\\", "\\\\").Replace("\"", "\\\"");
      var query = $"artist:\"{escapedArtist}\"";
      var searchUrl = $"{MusicBrainzArtistUrl}/?query={Uri.EscapeDataString(query)}&fmt=json&limit=5";
      var searchJson = await GetStringAsync(searchUrl, cancellationToken);
      using var searchDocument = JsonDocument.Parse(searchJson);

      JsonElement chosenSearchArtist = default;
      var hasSearchArtist = false;
      if (searchDocument.RootElement.TryGetProperty("artists", out var artists) &&
          artists.ValueKind == JsonValueKind.Array &&
          artists.GetArrayLength() > 0)
      {
        var exactNameMatch = false;
        foreach (var candidate in artists.EnumerateArray())
        {
          var candidateId = GetString(candidate, "id");
          if (!string.IsNullOrWhiteSpace(musicBrainzArtistId))
          {
            if (string.Equals(candidateId, musicBrainzArtistId, StringComparison.OrdinalIgnoreCase))
            {
              chosenSearchArtist = candidate;
              hasSearchArtist = true;
              break;
            }

            continue;
          }

          if (!hasSearchArtist)
          {
            chosenSearchArtist = candidate;
            hasSearchArtist = true;
          }

          if (!exactNameMatch)
          {
            var candidateName = GetString(candidate, "name");
            if (string.Equals(candidateName, artist, StringComparison.OrdinalIgnoreCase))
            {
              chosenSearchArtist = candidate;
              exactNameMatch = true;
            }
          }
        }
      }

      var id = musicBrainzArtistId?.Trim();
      if (hasSearchArtist)
      {
        ApplyArtistMetadata(result, chosenSearchArtist, artist);
        var chosenId = GetString(chosenSearchArtist, "id");
        if (!string.IsNullOrWhiteSpace(chosenId))
        {
          id = chosenId;
        }
      }

      if (string.IsNullOrWhiteSpace(id))
      {
        return;
      }

      result.MusicBrainzUrl = $"https://musicbrainz.org/artist/{id}";
      await Task.Delay(1000, cancellationToken);

      try
      {
        var lookupUrl = $"{MusicBrainzArtistUrl}/{Uri.EscapeDataString(id)}?inc=url-rels&fmt=json";
        var lookupJson = await GetStringAsync(lookupUrl, cancellationToken);
        using var lookupDocument = JsonDocument.Parse(lookupJson);
        var root = lookupDocument.RootElement;
        if (!hasSearchArtist)
        {
          ApplyArtistMetadata(result, root, artist);
        }

        ApplyRelations(result, root);
      }
      catch
      {
      }
    }

    private static void ApplyArtistMetadata(ArtistInfoResult result, JsonElement artist, string fallbackName)
    {
      var name = GetString(artist, "name");
      if (!string.IsNullOrWhiteSpace(name))
      {
        result.Name = name;
      }
      else if (string.IsNullOrWhiteSpace(result.Name))
      {
        result.Name = fallbackName;
      }

      var type = GetString(artist, "type");
      if (!string.IsNullOrWhiteSpace(type))
      {
        result.Type = type;
      }

      if (artist.TryGetProperty("area", out var area) && area.ValueKind == JsonValueKind.Object)
      {
        var areaName = GetString(area, "name");
        if (!string.IsNullOrWhiteSpace(areaName))
        {
          result.Area = areaName;
        }
      }

      if (string.IsNullOrWhiteSpace(result.Area))
      {
        var country = GetString(artist, "country");
        if (!string.IsNullOrWhiteSpace(country))
        {
          result.Area = country;
        }
      }

      var lifeSpan = BuildLifeSpan(artist);
      if (!string.IsNullOrWhiteSpace(lifeSpan))
      {
        result.LifeSpan = lifeSpan;
      }

      var tagValues = new List<(string Name, int Count)>();
      AddTags(tagValues, artist, "genres");
      AddTags(tagValues, artist, "tags");
      if (tagValues.Count > 0)
      {
        result.Tags = tagValues
          .GroupBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
          .Select(g => new { Name = g.First().Name, Count = g.Max(x => x.Count) })
          .OrderByDescending(x => x.Count)
          .ThenBy(x => x.Name)
          .Take(6)
          .Select(x => x.Name)
          .ToList();
      }
    }

    private static void ApplyRelations(ArtistInfoResult result, JsonElement root)
    {
      if (!root.TryGetProperty("relations", out var relations) || relations.ValueKind != JsonValueKind.Array)
      {
        return;
      }

      foreach (var relation in relations.EnumerateArray())
      {
        var relationType = GetString(relation, "type") ?? string.Empty;
        if (!relation.TryGetProperty("url", out var urlObject) || urlObject.ValueKind != JsonValueKind.Object)
        {
          continue;
        }

        var resource = GetString(urlObject, "resource");
        if (string.IsNullOrWhiteSpace(resource))
        {
          continue;
        }

        if (string.Equals(relationType, "wikipedia", StringComparison.OrdinalIgnoreCase) &&
            string.IsNullOrWhiteSpace(result.WikipediaUrl) &&
            Uri.TryCreate(resource, UriKind.Absolute, out var wikiUri) &&
            wikiUri.Host.Equals("en.wikipedia.org", StringComparison.OrdinalIgnoreCase))
        {
          result.WikipediaUrl = resource;
        }
        else if (string.Equals(relationType, "official homepage", StringComparison.OrdinalIgnoreCase) &&
                 string.IsNullOrWhiteSpace(result.OfficialUrl))
        {
          result.OfficialUrl = resource;
        }
      }
    }

    private static async Task FillFromWikipediaAsync(ArtistInfoResult result, string artist, CancellationToken cancellationToken)
    {
      WikipediaSummary summary = null;
      var title = GetWikipediaTitleFromUrl(result.WikipediaUrl);
      if (!string.IsNullOrWhiteSpace(title))
      {
        summary = await TryGetWikipediaSummaryAsync(title, cancellationToken);
      }

      if (summary == null)
      {
        var searchTerm = !string.IsNullOrWhiteSpace(result.Name) ? result.Name : artist;
        var searchUrl = $"{WikipediaApiUrl}?action=query&list=search&srsearch={Uri.EscapeDataString(searchTerm)}&srlimit=5&format=json&srnamespace=0";
        var searchJson = await GetStringAsync(searchUrl, cancellationToken);
        using var searchDocument = JsonDocument.Parse(searchJson);
        if (searchDocument.RootElement.TryGetProperty("query", out var query) &&
            query.TryGetProperty("search", out var search) &&
            search.ValueKind == JsonValueKind.Array)
        {
          foreach (var item in search.EnumerateArray())
          {
            var candidateTitle = GetString(item, "title");
            if (string.IsNullOrWhiteSpace(candidateTitle))
            {
              continue;
            }

            summary = await TryGetWikipediaSummaryAsync(candidateTitle, cancellationToken);
            if (summary != null)
            {
              break;
            }
          }
        }
      }

      if (summary == null)
      {
        return;
      }

      result.Summary = summary.Extract;
      if (!string.IsNullOrWhiteSpace(summary.Url))
      {
        result.WikipediaUrl = summary.Url;
      }

      if (string.IsNullOrWhiteSpace(result.Name))
      {
        result.Name = summary.Title;
      }
    }

    private static async Task<WikipediaSummary> TryGetWikipediaSummaryAsync(string title, CancellationToken cancellationToken)
    {
      try
      {
        var url = WikipediaSummaryUrl + Uri.EscapeDataString(title.Replace(' ', '_'));
        using var response = await Client.GetAsync(url, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
          return null;
        }

        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (string.Equals(GetString(root, "type"), "disambiguation", StringComparison.OrdinalIgnoreCase))
        {
          return null;
        }

        var extract = GetString(root, "extract");
        if (string.IsNullOrWhiteSpace(extract))
        {
          return null;
        }

        var pageUrl = string.Empty;
        if (root.TryGetProperty("content_urls", out var contentUrls) &&
            contentUrls.TryGetProperty("desktop", out var desktop))
        {
          pageUrl = GetString(desktop, "page") ?? string.Empty;
        }

        return new WikipediaSummary
        {
          Title = GetString(root, "title") ?? title,
          Extract = extract.Trim(),
          Url = pageUrl
        };
      }
      catch
      {
        return null;
      }
    }

    private static string GetWikipediaTitleFromUrl(string url)
    {
      if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
          !uri.Host.Equals("en.wikipedia.org", StringComparison.OrdinalIgnoreCase) ||
          !uri.AbsolutePath.StartsWith("/wiki/", StringComparison.OrdinalIgnoreCase))
      {
        return null;
      }

      return Uri.UnescapeDataString(uri.AbsolutePath[6..]).Replace('_', ' ');
    }

    private static void AddTags(List<(string Name, int Count)> target, JsonElement root, string propertyName)
    {
      if (!root.TryGetProperty(propertyName, out var tags) || tags.ValueKind != JsonValueKind.Array)
      {
        return;
      }

      foreach (var tag in tags.EnumerateArray())
      {
        var name = GetString(tag, "name");
        if (string.IsNullOrWhiteSpace(name))
        {
          continue;
        }

        var count = 0;
        if (tag.TryGetProperty("count", out var countElement) && countElement.ValueKind == JsonValueKind.Number)
        {
          countElement.TryGetInt32(out count);
        }

        target.Add((name, count));
      }
    }

    private static string BuildLifeSpan(JsonElement root)
    {
      if (!root.TryGetProperty("life-span", out var lifeSpan) || lifeSpan.ValueKind != JsonValueKind.Object)
      {
        return string.Empty;
      }

      var begin = GetYear(GetString(lifeSpan, "begin"));
      var end = GetYear(GetString(lifeSpan, "end"));
      if (!string.IsNullOrWhiteSpace(begin) && !string.IsNullOrWhiteSpace(end))
      {
        return $"{begin}–{end}";
      }

      if (!string.IsNullOrWhiteSpace(begin))
      {
        return $"{begin}–present";
      }

      return string.IsNullOrWhiteSpace(end) ? string.Empty : end;
    }

    private static string GetYear(string date)
    {
      if (string.IsNullOrWhiteSpace(date) || date.StartsWith("?"))
      {
        return null;
      }

      var trimmed = date.Trim();
      return trimmed.Length >= 4 ? trimmed[..4] : trimmed;
    }

    private static string GetString(JsonElement element, string propertyName)
    {
      if (element.ValueKind == JsonValueKind.Object &&
          element.TryGetProperty(propertyName, out var value) &&
          value.ValueKind == JsonValueKind.String)
      {
        return value.GetString();
      }

      return null;
    }

    private static async Task<string> GetStringAsync(string url, CancellationToken cancellationToken)
    {
      using var response = await Client.GetAsync(url, cancellationToken);
      response.EnsureSuccessStatusCode();
      return await response.Content.ReadAsStringAsync(cancellationToken);
    }

    private sealed class WikipediaSummary
    {
      public string Title { get; set; }
      public string Extract { get; set; }
      public string Url { get; set; }
    }
  }
}
