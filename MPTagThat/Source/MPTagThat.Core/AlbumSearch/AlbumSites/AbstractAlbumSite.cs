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
using System.Collections.Generic;
using System.Threading;

#endregion

namespace MPTagThat.Core.AlbumSearch.AlbumSites
{
  public abstract class AbstractAlbumSite : IDisposable
  {
    #region Variables

    public const string NotFound = "Not found";

    private bool _disposed;

    #endregion

    #region Properties

    // Artist
    protected readonly string ArtistName;
    // Album
    protected readonly string AlbumName;
    // Stop event
    protected WaitHandle MEventStopSiteSearches;
    // Time Limit
    protected readonly int TimeLimit;

    // Album
    protected List<Album> Albums = new List<Album>();

    // Complete
    protected bool Complete;

    // Token that is cancelled when the site search times out
    protected CancellationToken SearchCancellationToken { get; private set; }

    // Album Information
    public List<Album> AlbumInfo => Albums;

    // The AlbumSiteName
    public abstract string SiteName { get; }

    public abstract bool SiteActive();

    #endregion

    #region ctor

    protected AbstractAlbumSite(string artist, string album, WaitHandle mEventStopSiteSearches, int timeLimit)
    {
      // Artist
      ArtistName = artist;
      // AlbumName
      AlbumName = album;
      // Stop search event
      MEventStopSiteSearches = mEventStopSiteSearches;
      // Time Limit
      TimeLimit = timeLimit;
    }

    #endregion

    #region Methods

    protected abstract void GetAlbumInfoWithTimer();

    public void GetAlbumInfo()
    {
      using (var cancellationTokenSource = new CancellationTokenSource(TimeLimit))
      {
        SearchCancellationToken = cancellationTokenSource.Token;
        SearchCancellationToken.Register(() =>
        {
          Albums.Clear();
          Complete = true;
        });

        try
        {
          GetAlbumInfoWithTimer();
        }
        finally
        {
          SearchCancellationToken = CancellationToken.None;
        }
      }
    }

    public void Dispose()
    {
      Dispose(true);
      GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
      if (_disposed)
      {
        return;
      }

      if (disposing)
      {
        // No managed resources owned by the base class.
      }

      _disposed = true;
    }

    #endregion
  }
}
