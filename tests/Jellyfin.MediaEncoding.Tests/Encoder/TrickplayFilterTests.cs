using MediaBrowser.MediaEncoding.Encoder;
using Xunit;

namespace Jellyfin.MediaEncoding.Tests.Encoder;

public class TrickplayFilterTests
{
    [Fact]
    public void AddShowinfoBeforeFps_MovesLeadingFpsToEnd()
    {
        const string Input = "-vf \"fps=0.10000000149011612,setparams=color_primaries=bt709:color_trc=bt709:colorspace=bt709,scale_vaapi=w=320:h=180:format=nv12:out_range=pc:mode=hq,hwdownload,format=nv12\"";

        var result = MediaEncoder.AddShowinfoBeforeFps(Input);

        Assert.Equal(
            "-vf \"setparams=color_primaries=bt709:color_trc=bt709:colorspace=bt709,scale_vaapi=w=320:h=180:format=nv12:out_range=pc:mode=hq,hwdownload,format=nv12,showinfo,fps=0.10000000149011612\"",
            result);
    }

    [Fact]
    public void AddShowinfoBeforeFps_HandlesTrailingFps()
    {
        const string Input = "-vf \"bwdif=0:-1:0,scale=320:180,fps=0.1\"";

        var result = MediaEncoder.AddShowinfoBeforeFps(Input);

        Assert.Equal("-vf \"bwdif=0:-1:0,scale=320:180,showinfo,fps=0.1\"", result);
    }

    [Fact]
    public void AddShowinfoBeforeFps_PreservesPrefixAndSuffix()
    {
        const string Input = "-noautoscale -vf \"fps=0.1,scale=320:180\" -extra";

        var result = MediaEncoder.AddShowinfoBeforeFps(Input);

        Assert.Equal("-noautoscale -vf \"scale=320:180,showinfo,fps=0.1\" -extra", result);
    }

    [Fact]
    public void AddShowinfoBeforeFps_LeavesFilterWithoutFpsUnchanged()
    {
        const string Input = "-vf \"scale=320:180\"";

        Assert.Equal(Input, MediaEncoder.AddShowinfoBeforeFps(Input));
    }
}
