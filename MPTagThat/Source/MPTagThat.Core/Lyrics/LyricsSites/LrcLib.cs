#region Copyright (C) 2022 Team MediaPortal
// Copyright (C) 2022 Team MediaPortal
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
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;

#endregion

namespace MPTagThat.Core.Lyrics.LyricsSites
{
  /// <summary>
  /// LRCLIB (https://lrclib.net) - free, open lyrics API with no API key required.
  /// </summary>
  public class LrcLib : AbstractSite
  {
    #region const

    private const string SiteName = "LRCLIB";
    private const string SiteBaseUrl = "https://lrclib.net";
    private const string ApiUrl = SiteBaseUrl + "/api/get?artist_name={0}&track_name={1}";
    private const string UserAgent = "MPTagThat/1.0.0 (+https://www.team-mediaportal.com)";

    #endregion

    public LrcLib(string artist, string title, WaitHandle mEventStopSiteSearches, int timeLimit)
      : base(artist, title, mEventStopSiteSearches, timeLimit)
    {
    }

    #region interface implementation

    protected override void FindLyricsWithTimer()
    {
      var url = string.Format(ApiUrl, Uri.EscapeDataString(Artist), Uri.EscapeDataString(Title));

      using (var client = new LyricsWebClient(null, UserAgent))
      {
        try
        {
          var json = client.DownloadString(new Uri(url), SearchCancellationToken);
          using (var document = JsonDocument.Parse(json))
          {
            var root = document.RootElement;

            if (root.TryGetProperty("plainLyrics", out var plain) && plain.ValueKind == JsonValueKind.String)
            {
              LyricText = plain.GetString() ?? string.Empty;
            }

            if (string.IsNullOrWhiteSpace(LyricText) &&
                root.TryGetProperty("syncedLyrics", out var synced) &&
                synced.ValueKind == JsonValueKind.String)
            {
              LyricText = synced.GetString() ?? string.Empty;
              // Convert LRC to plain text when no plain lyrics are provided.
              LyricText = Regex.Replace(LyricText, @"^\s*\[\d{2}:\d{2}(?:\.\d+)?\]\s*", string.Empty, RegexOptions.Multiline);
            }
          }
        }
        catch
        {
          LyricText = NotFound;
        }
        finally
        {
          Complete = true;
        }
      }

      LyricText = string.IsNullOrWhiteSpace(LyricText) ? NotFound : LyricText.Trim();
    }

    public override LyricType GetLyricType()
    {
      return LyricType.UnsyncedLyrics;
    }

    public override SiteType GetSiteType()
    {
      return SiteType.Api;
    }

    public override SiteComplexity GetSiteComplexity()
    {
      return SiteComplexity.OneStep;
    }

    public override SiteSpeed GetSiteSpeed()
    {
      return SiteSpeed.Fast;
    }

    public override bool SiteActive()
    {
      return true;
    }

    public override string Name => SiteName;

    public override string BaseUrl => SiteBaseUrl;

    #endregion
  }
}
