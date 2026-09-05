using Xarial.XCad.SolidWorks;

namespace AieasyPlm.SwAddin.Core.Services;

/// <summary>全局服务定位器（用于 WPF 控件获取依赖，xCAD 要求无参构造）</summary>
public static class SwServices
{
    public static AuthService Auth { get; private set; }
    public static PlmApiService Api { get; private set; }
    public static SwDocumentService SwDoc { get; private set; }
    public static SyncService Sync { get; private set; }
    public static ConfigService Config { get; private set; }
    public static LogService Log { get; private set; }
    public static ISwApplication SwApp { get; private set; }

    public static void Initialize(
        AuthService auth, PlmApiService api, SwDocumentService swDoc,
        SyncService sync, ConfigService config, LogService log,
        ISwApplication swApp)
    {
        Auth = auth;
        Api = api;
        SwDoc = swDoc;
        Sync = sync;
        Config = config;
        Log = log;
        SwApp = swApp;
    }
}
