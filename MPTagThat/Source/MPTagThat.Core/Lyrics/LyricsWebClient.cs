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
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;

#endregion

namespace MPTagThat.Core.Lyrics
{
  /// <summary>
  /// Some sites need to send cookies and a valid User Agent, so we use this class to enable a cookie container.
  /// </summary>
  internal class LyricsWebClient : IDisposable
  {
    private const string DefaultUserAgent = @"Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/158.0.0.0 Safari/537.36";

    private readonly HttpClient _httpClient;

    public LyricsWebClient()
      : this(null, null)
    {
    }

    public LyricsWebClient(string referer)
      : this(referer, null)
    {
    }

    public LyricsWebClient(string referer, string userAgent)
    {
      var handler = new HttpClientHandler
      {
        CookieContainer = new CookieContainer(),
        UseCookies = true,
        DefaultProxyCredentials = CredentialCache.DefaultCredentials
      };

      _httpClient = new HttpClient(handler) { Timeout = System.Threading.Timeout.InfiniteTimeSpan };

      var effectiveUserAgent = string.IsNullOrWhiteSpace(userAgent) ? DefaultUserAgent : userAgent;
      if (!_httpClient.DefaultRequestHeaders.UserAgent.TryParseAdd(effectiveUserAgent))
      {
        _httpClient.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", effectiveUserAgent);
      }

      if (!string.IsNullOrEmpty(referer))
      {
        _httpClient.DefaultRequestHeaders.Referrer = new Uri(referer);
      }
    }

    public Uri ResponseUri { get; private set; }

    public string DownloadString(Uri address, CancellationToken cancellationToken = default)
    {
      using (var response = _httpClient.GetAsync(address, HttpCompletionOption.ResponseContentRead, cancellationToken).GetAwaiter().GetResult())
      {
        response.EnsureSuccessStatusCode();
        ResponseUri = response.RequestMessage?.RequestUri ?? address;
        var data = response.Content.ReadAsByteArrayAsync(cancellationToken).GetAwaiter().GetResult();
        return Encoding.UTF8.GetString(data);
      }
    }

    public void Dispose()
    {
      _httpClient.Dispose();
    }
  }
}
