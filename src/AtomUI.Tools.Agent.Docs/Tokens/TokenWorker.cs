using System.Reflection;
using System.Runtime.Loader;

namespace AtomUI.Tools.Agent.Docs.Tokens;

internal sealed record WorkerAssembly(string Identity, BuildFile File, bool ProductOutput);
internal sealed record WorkerRequest(TokenProvider Provider, WorkerAssembly[] Assemblies, BuildFile[] SupportFiles);

internal static class TokenWorker
{
    public const string Command = "__token-worker";

    public static async Task<string> RunAsync(string root, string product, TokenProvider provider, TokenRuntime runtime,
        TextWriter diagnostics, CancellationToken cancellationToken, TimeSpan? timeout = null)
    {
        var temp = Directory.CreateTempSubdirectory("atomui-token-worker-");
        try
        {
            var request = Path.Combine(temp.FullName, "request.json");
            var answer = Path.Combine(temp.FullName, "values.json");
            var inputs = new WorkerRequest(provider, runtime.Assemblies.Select(a =>
                new WorkerAssembly(a.Metadata.Name.FullName, a.File, a.ProductOutput)).ToArray(), runtime.SupportFiles);
            File.WriteAllText(request, TokenEvidence.Json(inputs), TokenEvidence.Utf8);
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(timeout ?? TimeSpan.FromSeconds(90));
            TokenProcessResult result;
            try
            {
                result = await TokenProcess.DotnetAsync(root, [typeof(Program).Assembly.Location, Command, request, answer], deadline.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new InvalidDataException($"Token worker timed out for '{product}' ({provider.Display}).");
            }
            if (!string.IsNullOrWhiteSpace(result.Output))
                diagnostics.WriteLine($"Token worker '{product}' stdout: {result.Output.TrimEnd()}");
            if (result.Code != 0 || !File.Exists(answer))
                throw new InvalidDataException($"Token worker for '{product}' ({provider.Display}) failed ({result.Code}): {result.Error.TrimEnd()}");
            if (!string.IsNullOrWhiteSpace(result.Error))
                diagnostics.WriteLine($"Token worker '{product}' stderr: {result.Error.TrimEnd()}");
            return TokenEvidence.Utf8.GetString(File.ReadAllBytes(answer));
        }
        finally { temp.Delete(recursive: true); }
    }

    public static int Execute(string[] args)
    {
        if (args.Length != 2)
            throw new ArgumentException("Token worker requires request and result paths.");
        var request = TokenEvidence.Read<WorkerRequest>(args[0]);
        foreach (var file in request.Assemblies.Select(a => a.File).Concat(request.SupportFiles))
            TokenEvidence.RequireHash(file.Path, file.Sha256);
        var context = new ProductLoadContext(request);
        var arguments = request.Assemblies.Where(a => a.ProductOutput)
            .OrderBy(a => a.Identity, StringComparer.Ordinal).Select(context.LoadVerified).ToArray();
        var entry = context.LoadVerified(request.Assemblies.Single(a => a.Identity == request.Provider.Identity && a.File == request.Provider.Assembly));
        var type = entry.GetType(request.Provider.Type, throwOnError: true, ignoreCase: false)!;
        var methods = type.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.Static)
            .Where(m => m.Name == request.Provider.Method && !m.ContainsGenericParameters && m.ReturnType == typeof(string) &&
                m.GetParameters() is [{ ParameterType: var parameter }] && parameter == typeof(IReadOnlyList<Assembly>)).ToArray();
        if (methods.Length != 1)
            throw new InvalidDataException($"Runtime signature mismatch for {request.Provider.Display}.");
        string values;
        try
        {
            values = methods[0].Invoke(null, [Array.AsReadOnly(arguments)]) as string
                ?? throw new InvalidDataException("The Token provider returned no JSON.");
        }
        catch (TargetInvocationException ex) when (ex.InnerException is { } cause)
        {
            throw new InvalidDataException($"{cause.GetType().Name}: {cause.Message}", cause);
        }
        File.WriteAllText(args[1], values, TokenEvidence.Utf8);
        return 0;
    }

    private sealed class ProductLoadContext(WorkerRequest request) : AssemblyLoadContext("AtomUI Agent Token provider")
    {
        private readonly Dictionary<string, Assembly> _loaded = new(StringComparer.OrdinalIgnoreCase);
        private readonly AssemblyDependencyResolver _resolver = new(request.Provider.Assembly.Path);

        public Assembly LoadVerified(WorkerAssembly assembly)
        {
            if (_loaded.TryGetValue(assembly.Identity, out var loaded))
                return loaded;
            TokenEvidence.RequireHash(assembly.File.Path, assembly.File.Sha256);
            loaded = LoadFromAssemblyPath(assembly.File.Path);
            _loaded[assembly.Identity] = loaded;
            return loaded;
        }

        protected override Assembly? Load(AssemblyName name)
        {
            if (TokenRuntime.IsFramework(name.Name))
                return null;
            var assembly = request.Assemblies.SingleOrDefault(a => a.Identity.Equals(name.FullName, StringComparison.OrdinalIgnoreCase))
                ?? throw new FileNotFoundException($"'{name.FullName}' is absent from the verified runtime dependencies.");
            return LoadVerified(assembly);
        }

        protected override IntPtr LoadUnmanagedDll(string name)
        {
            var resolved = _resolver.ResolveUnmanagedDllToPath(name);
            var file = request.SupportFiles.FirstOrDefault(f => f.Path == resolved);
            if (file is null && resolved is not null)
                throw new DllNotFoundException($"Native dependency '{resolved}' is absent from the build evidence.");
            if (file is null)
            {
                var candidates = request.SupportFiles.Where(f => NativeNameMatches(f.Path, name)).ToArray();
                if (candidates.Select(f => f.Sha256).Distinct(StringComparer.Ordinal).Count() > 1)
                    throw new DllNotFoundException($"Native dependency '{name}' has conflicting build evidence.");
                file = candidates.FirstOrDefault();
            }
            if (file is null)
                return IntPtr.Zero;
            TokenEvidence.RequireHash(file.Path, file.Sha256);
            return LoadUnmanagedDllFromPath(file.Path);
        }

        private static bool NativeNameMatches(string path, string name)
        {
            var file = Path.GetFileName(path);
            if (file == name)
                return true;
            var suffix = OperatingSystem.IsWindows() ? ".dll" : OperatingSystem.IsMacOS() ? ".dylib" : ".so";
            return file == name + suffix || file == "lib" + name + suffix;
        }
    }
}
