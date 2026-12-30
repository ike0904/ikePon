using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ikePon.UI.Windows;

/// <summary>
/// 静止画を、写真に記録された向き（EXIF の Orientation）に従ってまっすぐにして読み込む（v3.0.2〜）。
/// スマホで縦に撮った写真が横倒しで映らないように。その上にパッドの「映像の回転」を時計回りに足す。
/// 向きの判定はイケスライドショーの ImageLoader と同じ
/// </summary>
public static class OrientedImage
{
    /// <summary>読み込めなければ null。rotationDeg は時計回り（0 / 90 / 180 / 270）</summary>
    public static BitmapSource? Load(string? path, int rotationDeg = 0)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        try
        {
            byte[] data = File.ReadAllBytes(path); // ファイルをつかんだままにしない
            var decoder = BitmapDecoder.Create(new MemoryStream(data), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            BitmapSource frame = decoder.Frames[0];
            int orientation = ReadOrientation(decoder.Frames[0]);

            Matrix? m = OrientationMatrix(orientation);
            int rot = ((rotationDeg % 360) + 360) % 360;
            if (rot != 0) m = Matrix.Multiply(m ?? Matrix.Identity, RotationMatrix(rot));

            BitmapSource result = m is { } mx ? new TransformedBitmap(frame, new MatrixTransform(mx)) : frame;
            result.Freeze();
            return result;
        }
        catch (Exception ex)
        {
            Logger.Log($"[Image] load failed: {path} {ex.Message}");
            return null;
        }
    }

    private static int ReadOrientation(BitmapFrame frame)
    {
        try
        {
            if (frame.Metadata is BitmapMetadata meta && meta.ContainsQuery("System.Photo.Orientation"))
            {
                var value = meta.GetQuery("System.Photo.Orientation");
                if (value != null) return Convert.ToInt32(value);
            }
        }
        catch
        {
            // PNG / WebP などメタデータ非対応の形式
        }
        return 1;
    }

    private static Matrix? OrientationMatrix(int orientation) => orientation switch
    {
        2 => new Matrix(-1, 0, 0, 1, 0, 0),   // 左右反転
        3 => new Matrix(-1, 0, 0, -1, 0, 0),  // 180°
        4 => new Matrix(1, 0, 0, -1, 0, 0),   // 上下反転
        5 => new Matrix(0, 1, 1, 0, 0, 0),    // 転置
        6 => new Matrix(0, 1, -1, 0, 0, 0),   // 時計回り90°
        7 => new Matrix(0, -1, -1, 0, 0, 0),  // 反転転置
        8 => new Matrix(0, -1, 1, 0, 0, 0),   // 反時計回り90°
        _ => null,
    };

    private static Matrix RotationMatrix(int degreesCw) => degreesCw switch
    {
        90  => new Matrix(0, 1, -1, 0, 0, 0),
        180 => new Matrix(-1, 0, 0, -1, 0, 0),
        270 => new Matrix(0, -1, 1, 0, 0, 0),
        _   => Matrix.Identity,
    };
}
