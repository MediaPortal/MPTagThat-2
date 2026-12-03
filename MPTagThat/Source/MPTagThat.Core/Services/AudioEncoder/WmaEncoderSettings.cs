using MPTagThat.Core.Services.Settings.Setting;
using System.IO;

namespace MPTagThat.Core.Services.AudioEncoder.Encoders
{
  /// <summary>WMA encoder settings (Windows ACM codec, command-line via wmacmd or similar).</summary>
  public class WmaEncoderSettings : IEncoderSettings
  {
    private readonly Options _options;
    public string Extension => "wma";

    public WmaEncoderSettings(Options options) => _options = options;

    public string BuildCommandLine(string encoderDirectory, string outputFile)
    {
      var wmacmd = Path.Combine(encoderDirectory, "wmacmd.exe");
      var fmt = _options.MainSettings.RipEncoderWMA;
      var bitrate = _options.MainSettings.RipEncoderWMABitRate;
      var cbrVbr = _options.MainSettings.RipEncoderWMACbrVbr;
      var sample = _options.MainSettings.RipEncoderWMASample.Split(',');
      var bits = sample[0] == "24" ? "-24bit" : "";

      var modeFlag = cbrVbr == "Vbr" ? $"-vbr {bitrate}" : $"-cbr {bitrate}";
      var proFlag = (fmt == "wmapro" || fmt == "wmalossless") ? "-pro" : "";
      return $"\"{wmacmd}\" {proFlag} {modeFlag} {bits} - \"{outputFile}\"";
    }
  }
}
