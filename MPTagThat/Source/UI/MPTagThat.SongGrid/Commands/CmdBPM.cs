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

using MPTagThat.Core.Common.Song;
using System;
using System.Threading.Tasks;
using ManagedBass;
using ManagedBass.Fx;

#endregion


namespace MPTagThat.SongGrid.Commands
{
  [SupportedCommandType("Bpm")]
  public class CmdBpm : Command
  {
    #region ctor

    public CmdBpm(object[] parameters)
    {

    }

    #endregion

    #region Command Implementation

    public override Task<(bool Changed, SongData song)> Execute(SongData song)
    {
      int stream = Bass.CreateStream(song.FullFileName, 0, 0, BassFlags.Decode);
      if (stream == 0)
      {
        log.Error("BPM: Could not create stream for {0}. {1}", song.FullFileName, Bass.LastError.ToString());
        return Task.FromResult((false, song));
      }

      double len = Bass.ChannelBytes2Seconds(stream, Bass.ChannelGetLength(stream, PositionFlags.Bytes));
      var bpm = BassFx.BPMDecodeGet(stream, 0.0, len, 0,
        BassFlags.FxBpmBackground | BassFlags.FxFreeSource | BassFlags.FXBpmMult2, null, IntPtr.Zero);

      song.BPM = Convert.ToInt32(bpm);
      BassFx.BPMFree(stream);
      return Task.FromResult((true, song));
    }

    #endregion
  }
}
