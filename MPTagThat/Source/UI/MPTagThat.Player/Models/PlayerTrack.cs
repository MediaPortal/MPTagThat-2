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

using MPTagThat.Core.Common.Song;
using System;
using System.IO;
using System.Windows.Media.Imaging;

#endregion

namespace MPTagThat.Player.Models
{
  /// <summary>
  /// A track shown in the player playlist
  /// </summary>
  public class PlayerTrack
  {
    private readonly Func<PlayerTrack, BitmapImage> _coverArtLoader;
    private BitmapImage _coverArt;
    private bool _coverArtLoaded;

    public PlayerTrack(SongData song, Func<PlayerTrack, BitmapImage> coverArtLoader = null)
    {
      Song = song ?? throw new ArgumentNullException(nameof(song));
      _coverArtLoader = coverArtLoader;
    }

    public SongData Song { get; }

    public string FileName => Song.FullFileName;

    public string Title => string.IsNullOrWhiteSpace(Song.Title)
      ? Path.GetFileNameWithoutExtension(Song.FullFileName)
      : Song.Title;

    public string Artist
    {
      get
      {
        if (!string.IsNullOrWhiteSpace(Song.Artist))
        {
          return Song.Artist;
        }

        return !string.IsNullOrWhiteSpace(Song.AlbumArtist) ? Song.AlbumArtist : string.Empty;
      }
    }

    public string Album => Song.Album ?? string.Empty;

    public BitmapImage CoverArt
    {
      get
      {
        if (!_coverArtLoaded)
        {
          _coverArtLoaded = true;
          _coverArt = _coverArtLoader?.Invoke(this);
        }

        return _coverArt;
      }
    }

    public string Duration
    {
      get
      {
        if (Song.DurationTimespan <= TimeSpan.Zero)
        {
          return string.Empty;
        }

        return !string.IsNullOrWhiteSpace(Song.Duration)
          ? Song.Duration
          : Song.DurationTimespan.ToString(@"m\:ss");
      }
    }

    public double DurationSeconds => Song.DurationTimespan.TotalSeconds;
  }
}
