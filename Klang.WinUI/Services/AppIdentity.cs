namespace Klang_WinUI.Services;

/// <summary>独立维护版的标识；上游来源与版本记录见 README 和 docs/UPSTREAM.md。</summary>
internal static class AppIdentity
{
    public const string Name = "Klang Soda";
#if HORIZON_PREVIEW
    public const string DataDirectoryName = "KlangSoda-FH6-Preview";
#else
    public const string DataDirectoryName = "KlangSoda";
#endif
#if HORIZON_PREVIEW
    public const string ApplicationId = "Bigcheese233.KlangSoda.HorizonPreview";
#else
    public const string ApplicationId = "Bigcheese233.KlangSoda";
#endif
    public const string Repository = "Bigcheese233/klang-soda";
}
