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

using ManagedBass;
using ManagedBass.Enc;
using MPTagThat.Core.Events;
using MPTagThat.Core.Services.AudioEncoder.Encoders;
using MPTagThat.Core.Services.Logging;
using MPTagThat.Core.Services.Settings;
using MPTagThat.Core.Services.Settings.Setting;
using Prism.Ioc;
using System;
using System.IO;

namespace MPTagThat.Core.Services.AudioEncoder
{
  public class AudioEncoder : IAudioEncoder
  {
    #region Variables

    private readonly string _pathToEncoders =
        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "bin\\Encoder\\");
    private string _encoderKey;
    private string _outFile;
    private readonly NLogLogger log;
    private readonly Options _options;
    private bool _isAborted;
    private int _encoderHandle; // HENCODE returned by BassEnc.EncodeStart

    #endregion

    #region ctor

    public AudioEncoder()
    {
      log = ContainerLocator.Current.Resolve<ILogger>()?.GetLogger;
      _options = ContainerLocator.Current.Resolve<ISettingsManager>()?.GetOptions;
    }

    #endregion

    #region IAudioEncoder Members

    public string SetEncoder(string encoder, string outFile)
    {
      _encoderKey = encoder;
      _outFile = outFile + "." + encoder; // simple default; factory also knows extension
                                          // Use the factory's extension as the authority
      var settings = EncoderSettingsFactory.Create(encoder, _options);
      _outFile = outFile + "." + settings.Extension;
      return _outFile;
    }

    public Errors StartEncoding(int stream, int rowIndex)
    {
      IEncoderSettings settings = EncoderSettingsFactory.Create(_encoderKey, _options);

      _encoderHandle = StartEncoder(stream, settings);

      if (_encoderHandle == 0)
      {
        log?.Error($"Failed to start encoder '{_encoderKey}': {Bass.LastError}");
        return Bass.LastError;
      }

      long chanLength = Bass.ChannelGetLength(stream);
      _isAborted = false;

      var evt = new GenericEvent { Action = "conversionprogress" };
      evt.MessageData.Add("rowindex", rowIndex);
      evt.MessageData.Add("percent", 0.0);

      var encBuffer = new byte[60000];
      while (Bass.ChannelIsActive(stream) == PlaybackState.Playing && !_isAborted)
      {
        Bass.ChannelGetData(stream, encBuffer, encBuffer.Length);
        long pos = Bass.ChannelGetPosition(stream);
        double percentComplete = pos / (double)chanLength * 100.0;

        evt.MessageData["percent"] = percentComplete;
        EventSystem.Publish(evt);
      }

      BassEnc.EncodeStop(_encoderHandle);
      _encoderHandle = 0;
      return Errors.OK;
    }

    public void AbortEncoding()
    {
      _isAborted = true;
      if (_encoderHandle != 0)
      {
        BassEnc.EncodeStop(_encoderHandle);
        _encoderHandle = 0;
      }
    }

    #endregion

    #region Private Methods

    private int StartEncoder(int stream, IEncoderSettings settings)
    {
      // WAV is a special case: BassEnc handles it natively with the PCM flag.
      if (settings is WavEncoderSettings)
      {
        return BassEnc.EncodeStart(
            stream,
            _outFile,
            EncodeFlags.PCM | EncodeFlags.AutoFree,
            null,
            IntPtr.Zero);
      }

      // OGG uses BassEnc_Ogg which takes an options string, not a full command line.
      if (settings is OggEncoderSettings)
      {
        string oggOptions = settings.BuildCommandLine(_pathToEncoders, _outFile);
        return BassEnc_Ogg.Start(stream, oggOptions, EncodeFlags.AutoFree, _outFile);
      }

      // OPUS uses BassEnc_Opus similarly.
      if (settings is OpusEncoderSettings)
      {
        string opusOptions = settings.BuildCommandLine(_pathToEncoders, _outFile);
        return BassEnc_Opus.Start(stream, opusOptions, EncodeFlags.AutoFree, _outFile);
      }

      // All other encoders: build the full command line and use BassEnc.EncodeStart.
      string cmdLine = settings.BuildCommandLine(_pathToEncoders, _outFile);
      log?.Debug($"Starting encoder with command line: {cmdLine}");

      return BassEnc.EncodeStart(
          stream,
          cmdLine,
          EncodeFlags.AutoFree,
          null,
          IntPtr.Zero);
    }

    #endregion
  }
}
