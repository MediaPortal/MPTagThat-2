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

using ManagedBass;
using Microsoft.Win32;
using MPTagThat.Core;
using MPTagThat.Core.ArtistInfo;
using MPTagThat.Core.Common.Song;
using MPTagThat.Core.Events;
using MPTagThat.Core.Lyrics.LyricsSites;
using MPTagThat.Core.Services.Logging;
using MPTagThat.Core.Services.MusicDatabase;
using MPTagThat.Core.Services.Settings;
using MPTagThat.Core.Services.Settings.Setting;
using MPTagThat.Player.Models;
using Prism.Commands;
using Prism.Events;
using Prism.Ioc;
using Prism.Mvvm;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WPFLocalizeExtension.Engine;

#endregion

namespace MPTagThat.Player.ViewModels
{
  public class PlayerViewModel : BindableBase
  {
    #region Variables

    private readonly NLogLogger log = ContainerLocator.Current.Resolve<ILogger>()?.GetLogger;
    private readonly Options _options = ContainerLocator.Current.Resolve<ISettingsManager>()?.GetOptions;
    private readonly DispatcherTimer _timer;
    private static readonly object PluginLock = new();
    private static bool _pluginsLoaded;
    private readonly Dictionary<string, string> _lyricsCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _artistInfoCache = new(StringComparer.OrdinalIgnoreCase);
    private int _stream;
    private bool _isPlaying;
    private bool _isSeeking;
    private bool _isLoading;
    private bool _isFetchingLyrics;
    private bool _isFetchingArtistInfo;

    #endregion

    #region Construction

    public PlayerViewModel()
    {
      log?.Info("Player: Initializing player view model");
      EnsureBassPluginsLoaded();

      _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
      _timer.Tick += OnTimerTick;

      Playlist = new ObservableCollection<PlayerTrack>();
      SearchResults = new ObservableCollection<PlayerTrack>();
      OpenFilesCommand = new DelegateCommand(OpenFiles);
      ClearPlaylistCommand = new DelegateCommand(ClearPlaylist);
      SearchDatabaseCommand = new DelegateCommand(SearchDatabase);
      AddToPlaylistCommand = new DelegateCommand<IList>(AddToPlaylist);
      LoadPlaylistCommand = new DelegateCommand(LoadPlaylist);
      SavePlaylistCommand = new DelegateCommand(SavePlaylist);
      ToggleSearchResultsCommand = new DelegateCommand(ToggleSearchResults);
      ToggleNowPlayingCommand = new DelegateCommand(ToggleNowPlaying);
      GetLyricsCommand = new DelegateCommand(GetLyrics);
      GetArtistInfoCommand = new DelegateCommand(GetArtistInfo);
      PlayCommand = new DelegateCommand(PlaySelected);
      PauseCommand = new DelegateCommand(Pause);
      PlayPauseCommand = new DelegateCommand(TogglePlayPause);
      StopCommand = new DelegateCommand(Stop);
      PreviousCommand = new DelegateCommand(PlayPrevious);
      NextCommand = new DelegateCommand(PlayNext);
      _volume = 80;

      EventSystem.Subscribe<GenericEvent>(OnMessageReceived, ThreadOption.UIThread);
      log?.Debug("Player: Player view model initialized");
    }

    #endregion

    #region Properties

    public ObservableCollection<PlayerTrack> Playlist { get; }

    public ObservableCollection<PlayerTrack> SearchResults { get; }

    private string _searchText = string.Empty;
    public string SearchText
    {
      get => _searchText;
      set => SetProperty(ref _searchText, value);
    }

    private bool _isSearchResultsExpanded;
    public bool IsSearchResultsExpanded
    {
      get => _isSearchResultsExpanded;
      set
      {
        if (SetProperty(ref _isSearchResultsExpanded, value))
        {
          RaisePropertyChanged(nameof(SearchResultsRowHeight));
        }
      }
    }

    public GridLength SearchResultsRowHeight => IsSearchResultsExpanded ? new GridLength(1, GridUnitType.Star) : new GridLength(0);

    private PlayerTrack _selectedTrack;
    public PlayerTrack SelectedTrack
    {
      get => _selectedTrack;
      set => SetProperty(ref _selectedTrack, value);
    }

    private PlayerTrack _currentTrack;
    public PlayerTrack CurrentTrack
    {
      get => _currentTrack;
      private set
      {
        if (SetProperty(ref _currentTrack, value))
        {
          RaisePropertyChanged(nameof(CurrentTitle));
          RaisePropertyChanged(nameof(CurrentArtist));
          RaisePropertyChanged(nameof(CurrentAlbum));
          OnCurrentTrackChanged(value);
        }
      }
    }

    public string CurrentTitle => CurrentTrack?.Title ?? string.Empty;

    public string CurrentArtist => CurrentTrack?.Artist ?? string.Empty;

    public string CurrentAlbum => CurrentTrack?.Album ?? string.Empty;

    private BitmapImage _coverArt;
    public BitmapImage CoverArt
    {
      get => _coverArt;
      private set
      {
        if (SetProperty(ref _coverArt, value))
        {
          RaisePropertyChanged(nameof(HasCoverArt));
        }
      }
    }

    public bool HasCoverArt => CoverArt != null;

    private double _position;
    public double Position
    {
      get => _position;
      set
      {
        if (SetProperty(ref _position, value))
        {
          RaisePropertyChanged(nameof(PositionText));
        }
      }
    }

    private double _duration;
    public double Duration
    {
      get => _duration;
      private set
      {
        if (SetProperty(ref _duration, value))
        {
          RaisePropertyChanged(nameof(DurationText));
        }
      }
    }

    public string PositionText => FormatTime(Position);

    public string DurationText => FormatTime(Duration);

    private double _volume;
    public double Volume
    {
      get => _volume;
      set
      {
        if (SetProperty(ref _volume, value) && _stream != 0)
        {
          Bass.ChannelSetAttribute(_stream, ChannelAttribute.Volume, value / 100.0);
        }
      }
    }

    private string _statusMessage;
    public string StatusMessage
    {
      get => _statusMessage;
      private set => SetProperty(ref _statusMessage, value);
    }

    private bool _isNowPlayingVisible;
    public bool IsNowPlayingVisible
    {
      get => _isNowPlayingVisible;
      set => SetProperty(ref _isNowPlayingVisible, value);
    }

    private string _lyricsText = string.Empty;
    public string LyricsText
    {
      get => _lyricsText;
      private set => SetProperty(ref _lyricsText, value);
    }

    private string _lyricsStatus = string.Empty;
    public string LyricsStatus
    {
      get => _lyricsStatus;
      private set => SetProperty(ref _lyricsStatus, value);
    }

    private string _artistInfoText = string.Empty;
    public string ArtistInfoText
    {
      get => _artistInfoText;
      private set => SetProperty(ref _artistInfoText, value);
    }

    private string _artistInfoStatus = string.Empty;
    public string ArtistInfoStatus
    {
      get => _artistInfoStatus;
      private set => SetProperty(ref _artistInfoStatus, value);
    }

    #endregion

    #region Commands

    public DelegateCommand OpenFilesCommand { get; }
    public DelegateCommand ClearPlaylistCommand { get; }
    public DelegateCommand LoadPlaylistCommand { get; }
    public DelegateCommand SavePlaylistCommand { get; }
    public DelegateCommand SearchDatabaseCommand { get; }
    public DelegateCommand<IList> AddToPlaylistCommand { get; }
    public DelegateCommand ToggleSearchResultsCommand { get; }
    public DelegateCommand ToggleNowPlayingCommand { get; }
    public DelegateCommand GetLyricsCommand { get; }
    public DelegateCommand GetArtistInfoCommand { get; }
    public DelegateCommand PlayCommand { get; }
    public DelegateCommand PauseCommand { get; }
    public DelegateCommand PlayPauseCommand { get; }
    public DelegateCommand StopCommand { get; }
    public DelegateCommand PreviousCommand { get; }
    public DelegateCommand NextCommand { get; }

    private void OpenFiles()
    {
      log?.Debug("Player: OpenFiles command invoked");
      if (_isLoading)
      {
        log?.Debug("Player: OpenFiles ignored because loading is in progress");
        return;
      }

      var dialog = new OpenFileDialog
      {
        Multiselect = true,
        Title = GetString("player_OpenFilesTitle"),
        Filter = GetString("player_FileFilter")
      };

      if (dialog.ShowDialog() != true)
      {
        log?.Debug("Player: OpenFiles cancelled by user");
        return;
      }

      log?.Info($"Player: Opening {dialog.FileNames.Length} selected file(s)");
      _isLoading = true;
      try
      {
        var songs = new List<SongData>();
        foreach (var file in dialog.FileNames)
        {
          try
          {
            var song = Song.Create(file);
            if (song != null)
            {
              songs.Add(song);
            }
          }
          catch (Exception ex)
          {
            log?.Error($"Player: Error reading file {file}: {ex.Message}");
          }
        }

        ApplySongs(songs, false);
        if (songs.Count == 0)
        {
          log?.Info("Player: No playable files were loaded");
          StatusMessage = GetString("player_NoSongsLoaded");
        }
      }
      finally
      {
        _isLoading = false;
      }
    }

    private void LoadPlaylist()
    {
      log?.Debug("Player: LoadPlaylist command invoked");
      if (_isLoading)
      {
        log?.Debug("Player: LoadPlaylist ignored because loading is in progress");
        return;
      }

      var dialog = new OpenFileDialog
      {
        Multiselect = false,
        Title = GetString("player_LoadPlaylistTitle"),
        Filter = GetString("player_PlaylistFilter")
      };

      if (dialog.ShowDialog() != true)
      {
        log?.Debug("Player: LoadPlaylist cancelled by user");
        return;
      }

      try
      {
        var playlistFolder = Path.GetDirectoryName(dialog.FileName) ?? string.Empty;
        var songs = new List<SongData>();
        var entryCount = 0;

        foreach (var rawLine in File.ReadLines(dialog.FileName))
        {
          var line = rawLine.Trim();
          if (string.IsNullOrEmpty(line) || line.StartsWith("#"))
          {
            continue;
          }

          if (line.Length >= 2 && line[0] == '"' && line[^1] == '"')
          {
            line = line[1..^1];
          }

          entryCount++;
          try
          {
            var file = Path.IsPathRooted(line)
              ? line
              : Path.GetFullPath(Path.Combine(playlistFolder, line));

            if (!File.Exists(file))
            {
              log?.Warn($"Player: Playlist entry file not found: {file}");
              continue;
            }

            var song = Song.Create(file);
            if (song != null)
            {
              songs.Add(song);
            }
          }
          catch (Exception ex)
          {
            log?.Warn($"Player: Error reading playlist entry '{line}': {ex.Message}");
          }
        }

        log?.Debug($"Player: Playlist '{dialog.FileName}' contained {entryCount} file entry/entries, {songs.Count} valid song(s)");
        if (songs.Count == 0)
        {
          log?.Info($"Player: No playable tracks found in playlist '{dialog.FileName}'");
          StatusMessage = GetString("player_NoSongsLoaded");
          return;
        }

        ApplySongs(songs, false);
        log?.Info($"Player: Loaded playlist '{dialog.FileName}' with {songs.Count} track(s)");
        StatusMessage = string.Format(GetString("player_PlaylistLoaded"), songs.Count);
      }
      catch (Exception ex)
      {
        log?.Error($"Player: Error loading playlist '{dialog.FileName}': {ex.Message}");
        StatusMessage = string.Format(GetString("player_Error"), ex.Message);
      }
    }

    private void SavePlaylist()
    {
      log?.Debug("Player: SavePlaylist command invoked");
      if (Playlist.Count == 0)
      {
        log?.Info("Player: SavePlaylist ignored because playlist is empty");
        StatusMessage = GetString("player_PlaylistEmpty");
        return;
      }

      var dialog = new SaveFileDialog
      {
        Title = GetString("player_SavePlaylistTitle"),
        Filter = GetString("player_PlaylistFilter"),
        DefaultExt = ".m3u",
        FileName = "playlist.m3u",
        AddExtension = true,
        OverwritePrompt = true
      };

      if (dialog.ShowDialog() != true)
      {
        log?.Debug("Player: SavePlaylist cancelled by user");
        return;
      }

      try
      {
        var lines = new List<string> { "#EXTM3U" };
        var savedCount = 0;
        foreach (var track in Playlist)
        {
          if (string.IsNullOrEmpty(track.FileName))
          {
            continue;
          }

          var duration = (int)Math.Round(track.DurationSeconds);
          lines.Add($"#EXTINF:{duration},{track.Artist} - {track.Title}");
          lines.Add(track.FileName);
          savedCount++;
        }

        File.WriteAllLines(dialog.FileName, lines, new UTF8Encoding(false));
        log?.Info($"Player: Saved playlist with {savedCount} track(s) to '{dialog.FileName}'");
        StatusMessage = string.Format(GetString("player_PlaylistSaved"), Path.GetFileName(dialog.FileName));
      }
      catch (Exception ex)
      {
        log?.Error($"Player: Error saving playlist to '{dialog.FileName}': {ex.Message}");
        StatusMessage = string.Format(GetString("player_Error"), ex.Message);
      }
    }

    public async void SearchDatabase()
    {
      var searchText = SearchText?.Trim();
      log?.Debug($"Player: SearchDatabase command invoked (search='{searchText}')");
      if (string.IsNullOrEmpty(searchText))
      {
        SearchResults.Clear();
        StatusMessage = string.Empty;
        log?.Debug("Player: Search ignored because the search text is empty");
        return;
      }

      if (_isLoading)
      {
        log?.Debug("Player: SearchDatabase ignored because loading is in progress");
        return;
      }

      if (!IsSearchResultsExpanded)
      {
        IsSearchResultsExpanded = true;
        log?.Debug("Player: Expanding search results panel for new search");
      }

      _isLoading = true;
      SearchResults.Clear();
      StatusMessage = GetString("player_Searching");
      var query = BuildSearchQuery(searchText);
      log?.Debug($"Player: Searching database for '{searchText}' with query: {query}");
      try
      {
        var db = ContainerLocator.Current.Resolve<IMusicDatabase>();
        var songs = await Task.Run(() => db?.ExecuteQuery(query));

        log?.Debug($"Player: Database search for '{searchText}' returned {songs?.Count ?? 0} song(s)");
        if (songs == null)
        {
          log?.Warn("Player: No database selected or search query failed");
          StatusMessage = GetString("player_NoDatabase");
          return;
        }

        var results = songs
          .Where(s => s != null && !string.IsNullOrEmpty(s.FullFileName))
          .OrderBy(s => s.Artist, StringComparer.CurrentCultureIgnoreCase)
          .ThenBy(s => s.Album, StringComparer.CurrentCultureIgnoreCase)
          .ThenBy(s => s.TrackNumber)
          .ThenBy(s => s.Title, StringComparer.CurrentCultureIgnoreCase);

        foreach (var song in results)
        {
          SearchResults.Add(new PlayerTrack(song, LoadCoverArt));
        }

        if (SearchResults.Count == 0)
        {
          log?.Info($"Player: No songs matched search '{searchText}'");
          StatusMessage = GetString("player_NoSearchResults");
        }
        else
        {
          log?.Info($"Player: Search for '{searchText}' returned {SearchResults.Count} song(s)");
          StatusMessage = string.Format(GetString("player_SearchResultsCount"), SearchResults.Count);
        }
      }
      catch (Exception ex)
      {
        log?.Error($"Player: Error searching database for '{searchText}': {ex.Message}");
        StatusMessage = string.Format(GetString("player_Error"), ex.Message);
      }
      finally
      {
        _isLoading = false;
      }
    }

    private void AddToPlaylist(IList items)
    {
      AddTracksToPlaylist(items?.OfType<PlayerTrack>().ToList());
    }

    public void AddSearchResultToPlaylist(PlayerTrack track)
    {
      if (track == null)
      {
        return;
      }

      log?.Debug($"Player: AddSearchResultToPlaylist requested for '{track.Title}'");
      AddTracksToPlaylist(new List<PlayerTrack> { track });
    }

    private void AddTracksToPlaylist(List<PlayerTrack> tracks)
    {
      log?.Debug($"Player: AddToPlaylist requested with {tracks?.Count ?? 0} selected result(s)");
      if (tracks == null || tracks.Count == 0)
      {
        log?.Debug("Player: No search results selected for adding to playlist");
        return;
      }

      var wasEmpty = Playlist.Count == 0;
      foreach (var track in tracks)
      {
        Playlist.Add(new PlayerTrack(track.Song, LoadCoverArt));
      }

      if (wasEmpty)
      {
        SelectedTrack = Playlist[0];
        CurrentTrack = SelectedTrack;
        CoverArt = CurrentTrack?.CoverArt;
        Duration = CurrentTrack?.DurationSeconds ?? 0;
        Position = 0;
      }

      log?.Info($"Player: Added {tracks.Count} track(s) from search results to playlist ({Playlist.Count} total)");
      StatusMessage = string.Format(GetString("player_AddedToPlaylist"), tracks.Count);
    }

    private void ToggleSearchResults()
    {
      IsSearchResultsExpanded = !IsSearchResultsExpanded;
      log?.Debug($"Player: Search results panel {(IsSearchResultsExpanded ? "expanded" : "collapsed")}");
    }

    private void ClearPlaylist()
    {
      log?.Info($"Player: Clearing playlist ({Playlist.Count} track(s))");
      Stop();
      SelectedTrack = null;
      Playlist.Clear();
      CurrentTrack = null;
      CoverArt = null;
      Duration = 0;
      Position = 0;
      StatusMessage = string.Empty;
      log?.Debug("Player: Playlist cleared");
    }

    public void MoveTrack(PlayerTrack dragged, PlayerTrack target, bool insertAfter)
    {
      if (dragged == null)
      {
        return;
      }

      var oldIndex = Playlist.IndexOf(dragged);
      if (oldIndex < 0)
      {
        log?.Warn($"Player: MoveTrack could not find track '{dragged.Title}' in playlist");
        return;
      }

      if (target == null)
      {
        var lastIndex = Playlist.Count - 1;
        if (oldIndex != lastIndex)
        {
          Playlist.Move(oldIndex, lastIndex);
          log?.Debug($"Player: Moved '{dragged.Title}' from index {oldIndex} to end of playlist");
        }

        SelectedTrack = dragged;
        return;
      }

      var targetIndex = Playlist.IndexOf(target);
      if (targetIndex < 0 || targetIndex == oldIndex)
      {
        return;
      }

      var newIndex = insertAfter ? targetIndex + 1 : targetIndex;
      if (newIndex > oldIndex)
      {
        newIndex--;
      }

      if (newIndex < 0)
      {
        newIndex = 0;
      }
      else if (newIndex >= Playlist.Count)
      {
        newIndex = Playlist.Count - 1;
      }

      if (newIndex != oldIndex)
      {
        Playlist.Move(oldIndex, newIndex);
        log?.Debug($"Player: Moved '{dragged.Title}' from index {oldIndex} to index {newIndex}");
      }

      SelectedTrack = dragged;
    }

    #endregion

    #region Playback

    public void PlaySelected()
    {
      log?.Debug($"Player: PlaySelected requested (selected='{SelectedTrack?.Title}', current='{CurrentTrack?.Title}')");
      if (Playlist.Count == 0)
      {
        log?.Debug("Player: PlaySelected ignored because playlist is empty");
        return;
      }

      var track = SelectedTrack ?? CurrentTrack ?? Playlist[0];
      if (_stream != 0 && track == CurrentTrack)
      {
        var state = Bass.ChannelIsActive(_stream);
        if (state == PlaybackState.Paused)
        {
          Bass.ChannelPlay(_stream, false);
          _isPlaying = true;
          log?.Info($"Player: Resuming playback of '{track.Title}'");
          return;
        }

        if (state == PlaybackState.Playing)
        {
          return;
        }
      }

      var index = Playlist.IndexOf(track);
      PlayIndex(index < 0 ? 0 : index);
    }

    private void Pause()
    {
      if (_stream != 0 && Bass.ChannelIsActive(_stream) == PlaybackState.Playing)
      {
        Bass.ChannelPause(_stream);
        log?.Info($"Player: Paused playback of '{CurrentTrack?.Title}'");
      }
      else
      {
        log?.Debug("Player: Pause ignored because no track is playing");
      }
    }

    private void TogglePlayPause()
    {
      log?.Debug("Player: TogglePlayPause command invoked");
      if (_stream != 0)
      {
        var state = Bass.ChannelIsActive(_stream);
        if (state == PlaybackState.Playing)
        {
          Bass.ChannelPause(_stream);
          log?.Info($"Player: Paused playback of '{CurrentTrack?.Title}'");
          return;
        }

        if (state == PlaybackState.Paused)
        {
          Bass.ChannelPlay(_stream, false);
          _isPlaying = true;
          log?.Info($"Player: Resuming playback of '{CurrentTrack?.Title}'");
          return;
        }
      }

      PlaySelected();
    }

    private void Stop()
    {
      if (_stream != 0)
      {
        log?.Info($"Player: Stopping playback of '{CurrentTrack?.Title}'");
      }
      else
      {
        log?.Debug("Player: Stop requested with no active stream");
      }

      FreeStream();
      _isPlaying = false;
      _isSeeking = false;
      _timer.Stop();
      Position = 0;
    }

    private void PlayPrevious()
    {
      log?.Debug("Player: PlayPrevious command invoked");
      if (Playlist.Count == 0)
      {
        log?.Debug("Player: PlayPrevious ignored because playlist is empty");
        return;
      }

      var current = CurrentTrack ?? SelectedTrack;
      var index = current != null ? Playlist.IndexOf(current) : -1;
      if (index > 0)
      {
        PlayIndex(index - 1);
      }
      else
      {
        PlayIndex(0);
      }
    }

    private void PlayNext()
    {
      log?.Debug("Player: PlayNext command invoked");
      if (Playlist.Count == 0)
      {
        log?.Debug("Player: PlayNext ignored because playlist is empty");
        return;
      }

      var current = CurrentTrack ?? SelectedTrack;
      var index = current != null ? Playlist.IndexOf(current) : -1;
      if (index + 1 < Playlist.Count)
      {
        PlayIndex(index + 1);
      }
      else
      {
        log?.Debug("Player: PlayNext ignored because the end of the playlist was reached");
      }
    }

    private void PlayNextInternal()
    {
      var current = CurrentTrack ?? SelectedTrack;
      var index = current != null ? Playlist.IndexOf(current) : -1;
      if (index >= 0 && index + 1 < Playlist.Count)
      {
        log?.Info($"Player: Advancing to next track '{Playlist[index + 1].Title}'");
        PlayIndex(index + 1);
      }
      else
      {
        log?.Info("Player: End of playlist reached");
        FreeStream();
        _isPlaying = false;
        _timer.Stop();
        Position = 0;
      }
    }

    private void PlayIndex(int index)
    {
      if (index < 0 || index >= Playlist.Count)
      {
        return;
      }

      var track = Playlist[index];
      log?.Debug($"Player: PlayIndex({index}) for '{track.Title}'");
      FreeStream();
      _isPlaying = false;
      _timer.Stop();

      SelectedTrack = track;
      CurrentTrack = track;
      CoverArt = track.CoverArt;
      Position = 0;

      if (string.IsNullOrEmpty(track.FileName) || !File.Exists(track.FileName))
      {
        log?.Warn($"Player: File not found for '{track.Title}': {track.FileName}");
        Duration = 0;
        StatusMessage = string.Format(GetString("player_FileNotFound"), track.FileName);
        return;
      }

      EnsureBassPluginsLoaded();
      var stream = Bass.CreateStream(track.FileName, 0, 0, BassFlags.Default);
      if (stream == 0)
      {
        log?.Error($"Player: BASS CreateStream failed for '{track.FileName}': {Bass.LastError}");
        Duration = 0;
        StatusMessage = string.Format(GetString("player_PlaybackError"), Bass.LastError);
        return;
      }

      _stream = stream;
      Bass.ChannelSetAttribute(_stream, ChannelAttribute.Volume, Volume / 100.0);
      var length = Bass.ChannelGetLength(_stream, PositionFlags.Bytes);
      Duration = length > 0 ? Bass.ChannelBytes2Seconds(_stream, length) : track.DurationSeconds;

      if (!Bass.ChannelPlay(_stream, true))
      {
        log?.Error($"Player: BASS ChannelPlay failed for '{track.FileName}': {Bass.LastError}");
        StatusMessage = string.Format(GetString("player_PlaybackError"), Bass.LastError);
        FreeStream();
        Duration = 0;
        return;
      }

      _isPlaying = true;
      _timer.Start();
      StatusMessage = string.Empty;
      log?.Info($"Player: Playback started for '{track.Title}' by '{track.Artist}' ({Duration:0.0}s)");
      log?.Debug($"Player: Active BASS stream handle {_stream}");
    }

    private void OnTimerTick(object sender, EventArgs e)
    {
      if (_stream == 0)
      {
        log?.Debug("Player: Timer stopped because the stream handle is zero");
        _timer.Stop();
        return;
      }

      var state = Bass.ChannelIsActive(_stream);
      if (state == PlaybackState.Stopped)
      {
        log?.Debug($"Player: Channel state is stopped (isPlaying={_isPlaying})");
        if (_isPlaying)
        {
          _isPlaying = false;
          PlayNextInternal();
        }
        else
        {
          _timer.Stop();
        }

        return;
      }

      if (_isSeeking)
      {
        return;
      }

      var position = Bass.ChannelGetPosition(_stream, PositionFlags.Bytes);
      Position = Bass.ChannelBytes2Seconds(_stream, position);
    }

    private void FreeStream()
    {
      if (_stream != 0)
      {
        log?.Debug($"Player: Freeing BASS stream {_stream}");
        try
        {
          Bass.StreamFree(_stream);
        }
        catch (Exception ex)
        {
          log?.Warn($"Player: Error freeing BASS stream: {ex.Message}");
        }

        _stream = 0;
      }
    }

    public void BeginSeek()
    {
      _isSeeking = true;
    }

    public void EndSeek()
    {
      if (!_isSeeking)
      {
        return;
      }

      _isSeeking = false;
      if (_stream != 0)
      {
        var bytes = Bass.ChannelSeconds2Bytes(_stream, Position);
        if (Bass.ChannelSetPosition(_stream, bytes, PositionFlags.Bytes))
        {
          log?.Debug($"Player: Seeked to {Position:0.0}s");
        }
        else
        {
          log?.Warn($"Player: Seek failed: {Bass.LastError}");
        }
      }
    }

    #endregion

    #region Now Playing

    private void ToggleNowPlaying()
    {
      IsNowPlayingVisible = !IsNowPlayingVisible;
      log?.Debug($"Player: Now Playing screen {(IsNowPlayingVisible ? "shown" : "hidden")}");
    }

    private void OnCurrentTrackChanged(PlayerTrack track)
    {
      LyricsStatus = string.Empty;
      ArtistInfoStatus = string.Empty;
      if (track == null)
      {
        LyricsText = string.Empty;
        ArtistInfoText = string.Empty;
        return;
      }

      if (_lyricsCache.TryGetValue(GetTrackKey(track), out var cachedLyrics))
      {
        LyricsText = cachedLyrics;
      }
      else if (!string.IsNullOrWhiteSpace(track.Song.Lyrics))
      {
        LyricsText = track.Song.Lyrics;
        log?.Debug($"Player: Loaded lyrics from tag for '{track.Title}'");
      }
      else
      {
        LyricsText = string.Empty;
      }

      ArtistInfoText = !string.IsNullOrWhiteSpace(track.Artist) && _artistInfoCache.TryGetValue(track.Artist, out var cachedArtistInfo)
        ? cachedArtistInfo
        : string.Empty;
      log?.Debug($"Player: Now Playing updated for '{track.Title}' by '{track.Artist}'");
    }

    private async void GetLyrics()
    {
      log?.Debug("Player: GetLyrics command invoked");
      var track = CurrentTrack;
      if (track == null)
      {
        LyricsStatus = GetString("player_NoTrack");
        return;
      }

      var artist = track.Artist;
      var title = track.Title;
      if (string.IsNullOrWhiteSpace(artist) || string.IsNullOrWhiteSpace(title))
      {
        LyricsStatus = GetString("player_LyricsNeedArtistTitle");
        return;
      }

      if (_isFetchingLyrics)
      {
        log?.Debug("Player: GetLyrics ignored because lyrics are already being fetched");
        return;
      }

      _isFetchingLyrics = true;
      LyricsStatus = GetString("player_Searching");
      log?.Info($"Player: Searching lyrics for '{artist}' - '{title}'");
      try
      {
        var lyrics = await Task.Run(() => FindLyricsFromSites(artist, title));
        if (string.IsNullOrWhiteSpace(lyrics))
        {
          log?.Info($"Player: No lyrics found for '{artist}' - '{title}'");
          if (ReferenceEquals(track, CurrentTrack))
          {
            LyricsStatus = GetString("player_LyricsNotFound");
          }

          return;
        }

        _lyricsCache[GetTrackKey(track)] = lyrics;
        if (ReferenceEquals(track, CurrentTrack))
        {
          LyricsText = lyrics;
          LyricsStatus = GetString("player_LyricsFound");
        }

        log?.Info($"Player: Found lyrics for '{artist}' - '{title}'");
      }
      catch (Exception ex)
      {
        log?.Error($"Player: Error searching lyrics for '{artist}' - '{title}': {ex.Message}");
        if (ReferenceEquals(track, CurrentTrack))
        {
          LyricsStatus = string.Format(GetString("player_Error"), ex.Message);
        }
      }
      finally
      {
        _isFetchingLyrics = false;
      }
    }

    private async void GetArtistInfo()
    {
      log?.Debug("Player: GetArtistInfo command invoked");
      var track = CurrentTrack;
      if (track == null)
      {
        ArtistInfoStatus = GetString("player_NoTrack");
        return;
      }

      var artist = track.Artist;
      if (string.IsNullOrWhiteSpace(artist))
      {
        ArtistInfoStatus = GetString("player_ArtistMissing");
        return;
      }

      if (_isFetchingArtistInfo)
      {
        log?.Debug("Player: GetArtistInfo ignored because artist information is already being fetched");
        return;
      }

      _isFetchingArtistInfo = true;
      ArtistInfoStatus = GetString("player_ArtistInfoFetching");
      log?.Info($"Player: Fetching artist information from Wikipedia and MusicBrainz for '{artist}'");
      try
      {
        var info = await WikipediaMusicBrainzArtistInfo.GetAsync(artist, track.Song.MusicBrainzArtistId);
        var text = FormatArtistInfo(info);
        if (string.IsNullOrWhiteSpace(text))
        {
          log?.Info($"Player: No artist information found for '{artist}'");
          if (ReferenceEquals(track, CurrentTrack))
          {
            ArtistInfoStatus = GetString("player_ArtistInfoNotFound");
          }

          return;
        }

        _artistInfoCache[artist] = text;
        if (ReferenceEquals(track, CurrentTrack) || string.Equals(CurrentTrack?.Artist, artist, StringComparison.OrdinalIgnoreCase))
        {
          ArtistInfoText = text;
          ArtistInfoStatus = GetString("player_ArtistInfoLoaded");
        }

        log?.Info($"Player: Retrieved artist information for '{artist}'");
      }
      catch (Exception ex)
      {
        log?.Error($"Player: Error fetching artist information for '{artist}': {ex.Message}");
        if (ReferenceEquals(track, CurrentTrack))
        {
          ArtistInfoStatus = string.Format(GetString("player_Error"), ex.Message);
        }
      }
      finally
      {
        _isFetchingArtistInfo = false;
      }
    }

    private string FindLyricsFromSites(string artist, string title)
    {
      var sites = _options?.MainSettings?.LyricSites;
      if (sites == null || sites.Count == 0)
      {
        sites = new List<string> { "LrcLib", "LyricsOvh", "Lyricsmode", "LyricsOnDemand" };
      }

      using var stopEvent = new ManualResetEvent(false);
      foreach (var siteName in sites)
      {
        try
        {
          var site = LyricsSiteFactory.Create(siteName, artist, title, stopEvent, 10000);
          if (site == null)
          {
            log?.Debug($"Player: Lyrics site '{siteName}' could not be created");
            continue;
          }

          if (!site.SiteActive())
          {
            log?.Debug($"Player: Lyrics site '{siteName}' is not active");
            continue;
          }

          log?.Debug($"Player: Querying lyrics site '{siteName}' for '{artist}' - '{title}'");
          site.FindLyrics();
          var lyric = site.Lyric;
          if (!string.IsNullOrWhiteSpace(lyric) && !string.Equals(lyric, AbstractSite.NotFound, StringComparison.OrdinalIgnoreCase))
          {
            log?.Debug($"Player: Lyrics site '{siteName}' returned lyrics");
            return lyric.Trim();
          }
        }
        catch (Exception ex)
        {
          log?.Warn($"Player: Lyrics site '{siteName}' failed: {ex.Message}");
        }
      }

      return null;
    }

    private string FormatArtistInfo(ArtistInfoResult info)
    {
      if (info == null)
      {
        return string.Empty;
      }

      var builder = new StringBuilder();
      if (!string.IsNullOrWhiteSpace(info.Name))
      {
        builder.AppendLine(info.Name);
      }

      if (info.Tags != null && info.Tags.Count > 0)
      {
        builder.AppendLine($"{GetString("player_ArtistInfoTags")}: {string.Join(", ", info.Tags)}");
      }

      if (!string.IsNullOrWhiteSpace(info.Type))
      {
        builder.AppendLine($"{GetString("player_ArtistInfoType")}: {info.Type}");
      }

      if (!string.IsNullOrWhiteSpace(info.Area))
      {
        builder.AppendLine($"{GetString("player_ArtistInfoArea")}: {info.Area}");
      }

      if (!string.IsNullOrWhiteSpace(info.LifeSpan))
      {
        builder.AppendLine($"{GetString("player_ArtistInfoYears")}: {info.LifeSpan}");
      }

      if (!string.IsNullOrWhiteSpace(info.OfficialUrl))
      {
        builder.AppendLine($"{GetString("player_ArtistInfoOfficial")}: {info.OfficialUrl}");
      }

      if (!string.IsNullOrWhiteSpace(info.WikipediaUrl))
      {
        builder.AppendLine($"{GetString("player_ArtistInfoWikipedia")}: {info.WikipediaUrl}");
      }

      if (!string.IsNullOrWhiteSpace(info.MusicBrainzUrl))
      {
        builder.AppendLine($"{GetString("player_ArtistInfoMusicBrainz")}: {info.MusicBrainzUrl}");
      }

      if (!string.IsNullOrWhiteSpace(info.Summary))
      {
        builder.AppendLine();
        builder.AppendLine(info.Summary);
      }

      return builder.ToString().Trim();
    }

    private static string GetTrackKey(PlayerTrack track)
    {
      return !string.IsNullOrEmpty(track.FileName) ? track.FileName : $"{track.Artist}|{track.Title}";
    }

    #endregion

    #region Helpers

    private void ApplySongs(List<SongData> songs, bool sort)
    {
      log?.Debug($"Player: Applying {songs?.Count ?? 0} song(s) to playlist (sort={sort})");
      FreeStream();
      _isPlaying = false;
      _timer.Stop();
      Playlist.Clear();

      if (songs != null)
      {
        IEnumerable<SongData> source = songs.Where(s => s != null && !string.IsNullOrEmpty(s.FullFileName));
        if (sort)
        {
          source = source.OrderBy(s => s.Artist, StringComparer.CurrentCultureIgnoreCase)
                         .ThenBy(s => s.Album, StringComparer.CurrentCultureIgnoreCase)
                         .ThenBy(s => s.TrackNumber)
                         .ThenBy(s => s.Title, StringComparer.CurrentCultureIgnoreCase);
        }

        foreach (var song in source)
        {
          Playlist.Add(new PlayerTrack(song, LoadCoverArt));
        }
      }

      SelectedTrack = Playlist.FirstOrDefault();
      CurrentTrack = SelectedTrack;
      CoverArt = CurrentTrack?.CoverArt;
      Position = 0;
      Duration = CurrentTrack?.DurationSeconds ?? 0;

      if (Playlist.Count > 0)
      {
        StatusMessage = string.Format(GetString("player_Loaded"), Playlist.Count);
      }

      log?.Info($"Player: Playlist now contains {Playlist.Count} track(s)");
    }

    private BitmapImage LoadCoverArt(PlayerTrack track)
    {
      if (track == null)
      {
        log?.Debug("Player: LoadCoverArt called without a track");
        return null;
      }

      try
      {
        byte[] data = null;
        if (track.Song.Pictures != null && track.Song.Pictures.Count > 0)
        {
          data = track.Song.Pictures[0]?.Data;
          if (data != null && data.Length > 0)
          {
            log?.Debug($"Player: Using embedded cover art for '{track.Title}' ({data.Length} bytes)");
          }
        }

        if ((data == null || data.Length == 0) && track.Song.PictureHashList != null && track.Song.PictureHashList.Count > 0)
        {
          var folder = _options?.StartupSettings?.CoverArtFolder;
          if (!string.IsNullOrEmpty(folder))
          {
            var coverFile = Path.Combine(folder, track.Song.PictureHashList[0] + ".png");
            if (File.Exists(coverFile))
            {
              data = File.ReadAllBytes(coverFile);
              log?.Debug($"Player: Using database cover art '{coverFile}' ({data.Length} bytes)");
            }
            else
            {
              log?.Debug($"Player: Database cover art file not found: {coverFile}");
            }
          }
        }

        if (data == null || data.Length == 0)
        {
          log?.Debug($"Player: No cover art found for '{track.Title}'");
        }

        return CreateBitmapImage(data);
      }
      catch (Exception ex)
      {
        log?.Warn($"Player: Error loading cover art: {ex.Message}");
        return null;
      }
    }

    private static BitmapImage CreateBitmapImage(byte[] data)
    {
      if (data == null || data.Length == 0)
      {
        return null;
      }

      using var stream = new MemoryStream(data);
      var image = new BitmapImage();
      image.BeginInit();
      image.CacheOption = BitmapCacheOption.OnLoad;
      image.CreateOptions = BitmapCreateOptions.PreservePixelFormat;
      image.StreamSource = stream;
      image.EndInit();
      image.Freeze();
      return image;
    }

    private void EnsureBassPluginsLoaded()
    {
      if (Bass.CurrentDevice < 0)
      {
        log?.Debug("Player: BASS not initialized; plugin loading deferred");
        return;
      }

      lock (PluginLock)
      {
        if (_pluginsLoaded)
        {
          return;
        }

        _pluginsLoaded = true;
        log?.Info("Player: Loading BASS plugins");
        var loadedCount = 0;
        try
        {
          var baseDir = AppContext.BaseDirectory;
          var pluginDirs = new[]
          {
            Path.Combine(baseDir, "Bin", "x64", "Plugins"),
            Path.Combine(baseDir, "x64", "Plugins")
          };

          foreach (var dir in pluginDirs)
          {
            if (!Directory.Exists(dir))
            {
              log?.Debug($"Player: Plugin directory not found: {dir}");
              continue;
            }

            log?.Debug($"Player: Loading BASS plugins from {dir}");
            foreach (var file in Directory.GetFiles(dir, "*.dll"))
            {
              try
              {
                if (Bass.PluginLoad(file) != 0)
                {
                  loadedCount++;
                }
                else
                {
                  log?.Debug($"Player: Skipping non-plugin or unloadable file {Path.GetFileName(file)}");
                }
              }
              catch (Exception ex)
              {
                log?.Warn($"Player: Error loading BASS plugin {file}: {ex.Message}");
              }
            }
          }
        }
        catch (Exception ex)
        {
          log?.Error($"Player: Error loading BASS plugins: {ex.Message}");
        }

        log?.Info($"Player: Loaded {loadedCount} BASS plugin(s)");
      }
    }

    private void OnMessageReceived(GenericEvent msg)
    {
      if (!string.Equals(msg.Action, "playercommand", StringComparison.OrdinalIgnoreCase) ||
          !msg.MessageData.ContainsKey("command"))
      {
        return;
      }

      var command = msg.MessageData["command"] as string;
      log?.Debug($"Player: Received player command '{command}'");
      switch (command)
      {
        case "ButtonPlayerOpenFiles":
          OpenFiles();
          break;

        case "ButtonPlayerNowPlaying":
          ToggleNowPlaying();
          break;

        case "ButtonPlayerLoadPlaylist":
          LoadPlaylist();
          break;

        case "ButtonPlayerSavePlaylist":
          SavePlaylist();
          break;

        case "ButtonPlayerClearPlaylist":
          ClearPlaylist();
          break;

        case "ButtonPlayerPrevious":
          PlayPrevious();
          break;

        case "ButtonPlayerPlayPause":
          TogglePlayPause();
          break;

        case "ButtonPlayerStop":
          Stop();
          break;

        case "ButtonPlayerNext":
          PlayNext();
          break;

        default:
          log?.Warn($"Player: Unknown player command '{command}'");
          break;
      }
    }

    private static string FormatTime(double seconds)
    {
      if (double.IsNaN(seconds) || seconds < 0)
      {
        seconds = 0;
      }

      var time = TimeSpan.FromSeconds(seconds);
      return time.TotalHours >= 1 ? time.ToString(@"h\:mm\:ss") : time.ToString(@"m\:ss");
    }

    private static string BuildSearchQuery(string searchText)
    {
      var term = searchText.Replace("\"", string.Empty);
      return $"dbview: Artist like \"%{term}%\" or AlbumArtist like \"%{term}%\" or Album like \"%{term}%\" or Title like \"%{term}%\" or Genre like \"%{term}%\"";
    }

    private static string GetString(string key)
    {
      try
      {
        return LocalizeDictionary.Instance.GetLocalizedObject("MPTagThat", "Strings", key, LocalizeDictionary.Instance.Culture)?.ToString() ?? key;
      }
      catch
      {
        return key;
      }
    }

    #endregion
  }
}
