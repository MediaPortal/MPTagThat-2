using MPTagThat.Core.Services.AudioEncoder.Encoders;
using MPTagThat.Core.Services.Settings.Setting;
using System;

namespace MPTagThat.Core.Services.AudioEncoder
{
  public static class EncoderSettingsFactory
  {
    public static IEncoderSettings Create(string encoderKey, Options options) =>
        encoderKey switch
        {
          "mp3" => new Mp3EncoderSettings(options),
          "ogg" => new OggEncoderSettings(options),
          "flac" => new FlacEncoderSettings(options),
          "opus" => new OpusEncoderSettings(options),
          "m4a" => new AacEncoderSettings(options),
          "wav" => new WavEncoderSettings(options),
          "wma" => new WmaEncoderSettings(options),
          "mpc" => new MpcEncoderSettings(options),
          "wv" => new WavPackEncoderSettings(options),
          _ => throw new NotSupportedException($"Encoder '{encoderKey}' is not supported.")
        };
  }
}
