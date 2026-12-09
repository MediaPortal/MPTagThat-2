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
using System.Text.RegularExpressions;
using System.Threading;

#endregion

namespace MPTagThat.Core.Lyrics.LyricsSites
{
  public class Lyrics007 : AbstractSite
  {
    #region const

    // Name
    private const string SiteName = "Lyrics007";

    // Base url
    private const string SiteBaseUrl = "https://www.lyrics007.com";

    #endregion const

    #region patterns

    // lyrics mark pattern 
    private const string LyricsMarkPattern = @".*<div class=""lyrics"">(.*)<\/div><";

    #endregion patterns

    public Lyrics007(string artist, string title, WaitHandle mEventStopSiteSearches, int timeLimit) : base(artist, title, mEventStopSiteSearches, timeLimit)
    {
    }

    #region interface implemetation

    protected override void FindLyricsWithTimer()
    {
      var artist = LyricUtil.RemoveFeatComment(Artist);
      artist = artist.Replace("#", "");
      var title = LyricUtil.TrimForParenthesis(Title);
      title = title.Replace("#", "");

      // Cannot find lyrics contaning non-English letters!

      var urlString = SiteBaseUrl + "/" + artist + " Lyrics/" + title + " Lyrics.html";

      using (var client = new LyricsWebClient())
      {
        try
        {
          ProcessResponse(client.DownloadString(new Uri(urlString), SearchCancellationToken));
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
    }

    public override LyricType GetLyricType()
    {
      return LyricType.UnsyncedLyrics;
    }

    public override SiteType GetSiteType()
    {
      return SiteType.Scrapper;
    }

    public override SiteComplexity GetSiteComplexity()
    {
      return SiteComplexity.OneStep;
    }

    public override SiteSpeed GetSiteSpeed()
    {
      return SiteSpeed.Medium;
    }

    public override bool SiteActive()
    {
      // lyrics007.com no longer resolves / is unreachable.
      return false;
    }

    public override string Name => SiteName;

    public override string BaseUrl => SiteBaseUrl;

    #endregion interface implemetation

    #region private methods

    private void ProcessResponse(string line)
    {
      var match = Regex.Match(line, LyricsMarkPattern, RegexOptions.IgnoreCase | RegexOptions.Singleline);
      if (match.Success)
      {
        LyricText = match.Groups[1].Value;
      }

      if (LyricText.Length > 0)
      {
        CleanLyrics();
      }
      else
      {
        LyricText = NotFound;
      }
    }

    // Cleans the lyrics
    private void CleanLyrics()
    {
      LyricText = LyricText.Replace("</script>", "");
      LyricText = LyricText.Replace("??s", "'s");
      LyricText = LyricText.Replace("??t", "'t");
      LyricText = LyricText.Replace("??m", "'m");
      LyricText = LyricText.Replace("??l", "'l");
      LyricText = LyricText.Replace("??v", "'v");
      LyricText = LyricText.Replace("?s", "'s");
      LyricText = LyricText.Replace("?t", "'t");
      LyricText = LyricText.Replace("?m", "'m");
      LyricText = LyricText.Replace("?l", "'l");
      LyricText = LyricText.Replace("?v", "'v");
      //LyricText = LyricText.Replace("<br>", "\r\n");
      //LyricText = LyricText.Replace("<br />", "\r\n");
      //LyricText = LyricText.Replace("<BR>", "\r\n");
      LyricText = LyricText.Replace("&amp;", "&");
      LyricText = Regex.Replace(LyricText, @"<span.*</span>", "", RegexOptions.Singleline);
      LyricText = Regex.Replace(LyricText, @"<.*?>", "", RegexOptions.Singleline);
      LyricText = Regex.Replace(LyricText, @"<!--.*-->", "", RegexOptions.Singleline);
      LyricText = LyricText.Trim();
    }

    #endregion private methods
  }
}
