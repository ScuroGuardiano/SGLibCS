using ScuroGuardiano.LibC;

namespace ScuroGuardiano.ChrootFileProvider.Internal;

public static class NativeExtensions
{
    extension(ref readonly statx_timestamp ts)
    {
        public DateTimeOffset ToDateTimeOffset()
        {
            var millis = ts.tv_sec * 1000 + ts.tv_nsec / 1_000_000;
            var minValue = DateTimeOffset.MinValue.ToUnixTimeMilliseconds();
            var maxValue = DateTimeOffset.MaxValue.ToUnixTimeMilliseconds();
            if (millis < minValue || millis > maxValue)
            {
                millis = 0;
            }

            return DateTimeOffset.FromUnixTimeMilliseconds(millis);
        }
    }
}
