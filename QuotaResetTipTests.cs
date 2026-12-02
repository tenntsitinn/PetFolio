using System;
using System.Drawing;

class QuotaResetTipTests
{
    static void Equal(object expected, object actual)
    {
        if (!expected.Equals(actual)) throw new Exception("Expected " + expected + "; got " + actual);
    }

    static void Main()
    {
        var now = new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);
        long epoch = (long)(now - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
        Equal("5h · Resets in 2h 18m", QuotaResetTip.Caption("5h", epoch + 8280, now));
        Equal("Week · Resets in 3d 6h", QuotaResetTip.Caption("Week", epoch + 280800, now));
        Equal("5h · Resets in 1m", QuotaResetTip.Caption("5h", epoch + 1, now));
        Equal("5h · Reset pending", QuotaResetTip.Caption("5h", epoch - 1, now));
        Equal("Week · Reset time unavailable", QuotaResetTip.Caption("Week", null, now));
        Equal(1, QuotaResetTip.Hit(new PointF(24, 34), true, true));
        Equal(2, QuotaResetTip.Hit(new PointF(120, 34), true, true));
        Equal(1, QuotaResetTip.Hit(new PointF(80, 34), true, true));
        Equal(1, QuotaResetTip.Hit(new PointF(24, 55), true, true));
        Equal(1, QuotaResetTip.Hit(new PointF(90, 70), true, true));
        Equal(2, QuotaResetTip.Hit(new PointF(140, 55), true, true));
        Equal(2, QuotaResetTip.Hit(new PointF(190, 70), true, true));
        Equal(0, QuotaResetTip.Hit(new PointF(108, 55), true, true));
        Equal(0, QuotaResetTip.Hit(new PointF(24, 20), true, true));
        Equal(0, QuotaResetTip.Hit(new PointF(24, 82), true, true));
        Equal(2, QuotaResetTip.Hit(new PointF(180, 70), false, true));
        Equal(2, QuotaResetTip.Hit(new PointF(24, 46), false, true));
        Equal(1, QuotaResetTip.Hit(new PointF(24, 46), true, false));
        Equal(0, QuotaResetTip.Hit(new PointF(24, 46), false, false));
        Console.WriteLine("Quota reset tooltip tests passed.");
    }
}
