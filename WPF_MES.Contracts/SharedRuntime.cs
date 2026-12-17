using System.IO;
using System.Reflection;
using System.Runtime.Loader;

namespace WPF_MES.Contracts;

/// <summary>
/// 主程序 SharedRuntime 目录的统一解析入口。
/// 放在该目录的程序集由默认 AssemblyLoadContext 加载，模块与插件共用同一份。
/// </summary>
public static class SharedRuntime
{
    /// <summary>共享依赖目录名，相对主程序 EXE 目录</summary>
    public const string FolderName = "SharedRuntime";

    /// <summary>共享依赖目录完整路径</summary>
    public static string FolderPath => Path.Combine(AppContext.BaseDirectory, FolderName);

    private static readonly object Sync = new();
    private static bool _registered;

    /// <summary>
    /// 注册默认加载上下文的兜底解析。应在加载任何模块/插件前调用；重复调用无副作用。
    /// </summary>
    public static void Register()
    {
        lock (Sync)
        {
            if (_registered) return;

            AssemblyLoadContext.Default.Resolving += OnDefaultResolving;
            _registered = true;
        }
    }

    /// <summary>
    /// 从 SharedRuntime 加载程序集到默认上下文。
    /// 找不到时返回 null，由调用方继续按自己的规则解析。
    /// </summary>
    public static Assembly? TryLoad(AssemblyName assemblyName)
    {
        var name = assemblyName.Name;
        if (string.IsNullOrWhiteSpace(name)) return null;

        var existing = AssemblyLoadContext.Default.Assemblies.FirstOrDefault(a =>
            string.Equals(a.GetName().Name, name, StringComparison.OrdinalIgnoreCase));
        if (existing is not null) return existing;

        var path = Path.Combine(FolderPath, name + ".dll");
        return File.Exists(path) ? AssemblyLoadContext.Default.LoadFromAssemblyPath(path) : null;
    }

    private static Assembly? OnDefaultResolving(AssemblyLoadContext context, AssemblyName assemblyName)
        => TryLoad(assemblyName);
}
