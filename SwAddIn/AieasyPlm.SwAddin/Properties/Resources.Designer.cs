using System.Drawing;
using System.IO;
using System.Reflection;

namespace AieasyPlm.SwAddin.Properties;

/// <summary>嵌入式图标资源（xCAD 通过静态属性反射获取）</summary>
public static class Resources
{
    public static Bitmap login => LoadIcon("AieasyPlm.SwAddin.Icons.login");
    public static Bitmap settings => LoadIcon("AieasyPlm.SwAddin.Icons.settings");
    public static Bitmap filelocation => LoadIcon("AieasyPlm.SwAddin.Icons.filelocation");
    public static Bitmap propertyedit => LoadIcon("AieasyPlm.SwAddin.Icons.propertyedit");
    public static Bitmap aidrawing => LoadIcon("AieasyPlm.SwAddin.Icons.aidrawing");
    public static Bitmap export => LoadIcon("AieasyPlm.SwAddin.Icons.export");
    public static Bitmap propertycard => LoadIcon("AieasyPlm.SwAddin.Icons.propertycard");
    public static Bitmap drawingtool => LoadIcon("AieasyPlm.SwAddin.Icons.drawingtool");
    public static Bitmap groovefeature => LoadIcon("AieasyPlm.SwAddin.Icons.groovefeature");
    public static Bitmap grooveouter => LoadIcon("AieasyPlm.SwAddin.Icons.grooveouter");
    public static Bitmap grooveinner => LoadIcon("AieasyPlm.SwAddin.Icons.grooveinner");
    public static Bitmap grooveface => LoadIcon("AieasyPlm.SwAddin.Icons.grooveface");
    public static Bitmap keyshaft => LoadIcon("AieasyPlm.SwAddin.Icons.keyshaft");
    public static Bitmap keyhole => LoadIcon("AieasyPlm.SwAddin.Icons.keyhole");

    private static Bitmap LoadIcon(string name)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        if (stream == null) return new Bitmap(20, 20);
        return new Bitmap(stream);
    }
}
