// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Gemini 4 Neon
// ====================================

using System.Globalization;

namespace ScuroGuardiano.Ports.Ms.Tests;

internal static class CultureTestHelper
{
    public static void RunWithCulture(string cultureName, Action action)
    {
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        CultureInfo originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo target = CultureInfo.GetCultureInfo(cultureName);
            CultureInfo.CurrentCulture = target;
            CultureInfo.CurrentUICulture = target;
            action();
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }
}
