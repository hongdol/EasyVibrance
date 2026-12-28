# Windows PowerShell 5.1, STA. Compare the WPF image path on a single runner.
param([Parameter(Mandatory)][string]$Baseline)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore,WindowsBase,System.Xaml
Add-Type -ReferencedAssemblies PresentationCore,WindowsBase,System.Xaml -TypeDefinition @'
using System;
using System.IO;
using System.Diagnostics;
using System.Globalization;
using System.Windows.Media.Imaging;

public static class BannerCost {
    // Force pixel materialization even if the codec would otherwise defer work.
    static readonly byte[] pixels = new byte[1280 * 340 * 4];
    static double Load(byte[] data, int width) {
        var timer = Stopwatch.StartNew();
        using (var input = new MemoryStream(data, false)) {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = width;
            image.StreamSource = input;
            image.EndInit();
            image.Freeze();
            if (image.PixelWidth != width || Math.Abs(image.PixelHeight - width*17/64.0) > 1)
                throw new InvalidDataException("Unexpected dimensions");
            image.CopyPixels(pixels, width * 4, 0);
        }
        return timer.Elapsed.TotalMilliseconds;
    }

    public static string Compare(string name, byte[] png, byte[] jpg, int width) {
        const int n = 51;
        var before = new double[n];
        var after = new double[n];
        for (int i = -5; i < n; i++) {
            double a, b;
            if (i % 2 == 0) { a = Load(png, 1280); b = Load(jpg, width); }
            else { b = Load(jpg, width); a = Load(png, 1280); }
            if (i >= 0) { before[i] = a; after[i] = b; }
        }
        Array.Sort(before);
        Array.Sort(after);
        return String.Format(CultureInfo.InvariantCulture,
            "EV_BANNER {0} width={1} pngMs={2:F3} jpgMs={3:F3} pngP95={4:F3} jpgP95={5:F3}",
            name, width, before[n/2], after[n/2], before[48], after[48]);
    }
}
'@
foreach ($name in 'display','prism') {
    $png = [IO.File]::ReadAllBytes((Resolve-Path "$Baseline/$name.png").Path)
    $jpg = [IO.File]::ReadAllBytes((Resolve-Path "$PSScriptRoot/../../assets/banners/$name.jpg").Path)
    foreach ($width in 640,800,960,1120,1280) {
        [BannerCost]::Compare($name,$png,$jpg,$width)
    }
}
