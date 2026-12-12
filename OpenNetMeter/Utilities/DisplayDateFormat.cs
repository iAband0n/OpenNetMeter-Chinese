using System;
using System.Globalization;

namespace OpenNetMeter.Utilities;

/// <summary>
/// Dates shown in the app and in HTML reports.
/// </summary>
internal static class DisplayDateFormat
{
    public static string Date(DateTime value) =>
        value.ToString("yyyy年M月d日", CultureInfo.InvariantCulture);

    public static string DateTime(DateTime value) =>
        value.ToString("yyyy年M月d日 HH:mm", CultureInfo.InvariantCulture);
}
