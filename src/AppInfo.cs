namespace RadioTrayWin11
{
    /// <summary>
    /// Единые имена приложения, чтобы не распылять их по исходникам.
    /// </summary>
    internal static class AppInfo
    {
        /// Отображаемое имя приложения.
        public const string Name = "RadioTray-Win11";

        /// Имя без дефиса: namespace, user agent, IPC-каналы, mutex'ы.
        public const string CodeName = "RadioTrayWin11";

        /// Имя исполняемого файла.
        public const string ExeName = "RadioTray-Win11.exe";

        /// Папка настроек в %APPDATA%.
        public const string DataDirName = "RadioTray-Win11";

        /// Прежние имена, нужны только для миграции.
        public const string LegacyName = "Radio++";
        public const string LegacyExeName = "RadioPlusPlus.exe";
        public const string LegacyDataDirName = "Radio++";
        public const string LegacyRunKeyName = "RadioPlusPlus";

        /// Имя значения автозапуска в HKCU\...\Run.
        public const string RunKeyName = "RadioTray-Win11";

        /// Адрес релизов GitHub.
        public const string ReleasesApiUrl = "https://api.github.com/repos/victor1810/RadioTray-Win11/releases/latest";
        public const string ReleasesPageUrl = "https://github.com/victor1810/RadioTray-Win11/releases/latest";
    }
}
