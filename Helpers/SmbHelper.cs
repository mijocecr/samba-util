/*using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SAMBA_Util.Helpers
{
    public static class SmbHelper
    {
        public static void OpenShare(string ip, string shareName, string? user, string? pass, string domain = "WORKGROUP")
        {
            try
            {
                // Limpiar el nombre por si el escáner incluye comentarios ("Youtube-Showcase|Prueba")
                string cleanShareName = shareName.Split('|')[0].Trim();
                string name = cleanShareName.Normalize(NormalizationForm.FormC);

                if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                {
                    OpenInWindows(ip, name, user, pass, domain);
                }
                else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
                {
                    OpenInMac(ip, name, user, pass, domain);
                }
                else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
                {
                    OpenInLinux(ip, name, user, pass, domain);
                }
                else
                {
                    NotifyError("Sistema operativo local no soportado.");
                }
            }
            catch (Exception ex)
            {
                NotifyError($"Error opening the SMB share: {ex.Message}");
            }
        }

        #region Implementaciones por Plataforma

        private static void OpenInWindows(string ip, string shareName, string? user, string? pass, string domain)
        {
            string uncPath = $@"\\{ip}\{shareName}";

            if (!string.IsNullOrWhiteSpace(user))
            {
                string passwordArg = string.IsNullOrEmpty(pass) ? "\"\"" : $"\"{pass}\"";
                string fullUser = string.IsNullOrEmpty(domain) ? user : $"{domain}\\{user}";

                var netUseInfo = new ProcessStartInfo
                {
                    FileName = "net",
                    Arguments = $"use \"{uncPath}\" {passwordArg} /user:\"{fullUser}\"",
                    CreateNoWindow = true,
                    UseShellExecute = false
                };

                using var netProcess = Process.Start(netUseInfo);
                netProcess?.WaitForExit(3000);
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = uncPath,
                UseShellExecute = true
            });
        }

        private static void OpenInMac(string ip, string shareName, string? user, string? pass, string domain)
        {
            string url = BuildSmbUrl(ip, shareName, user, pass, domain, includePassword: true);

            Process.Start(new ProcessStartInfo
            {
                FileName = "open",
                Arguments = $"\"{url}\"",
                UseShellExecute = false
            });
        }

        private static void OpenInLinux(string ip, string shareName, string? user, string? pass, string domain)
        {
            string cleanUrl = BuildSmbUrl(ip, shareName, user, pass, domain, includePassword: false);
            string fullUrl = BuildSmbUrl(ip, shareName, user, pass, domain, includePassword: true);

            // 1. Forzar el montaje interactivo / automático primero para asegurar que GVfs registre el volumen
            MountGvfsInteractive(cleanUrl, pass, domain);

            // Breve pausa para dar tiempo a que el demonio cree el punto de montaje físico
            Thread.Sleep(800);

            // 2. Buscar dinámicamente la ruta real montada en gvfs
            string? localGvfsPath = FindActiveGvfsMount(ip, shareName);

            if (!string.IsNullOrEmpty(localGvfsPath) && Directory.Exists(localGvfsPath))
            {
                if (TryExecuteProcess("gio", $"open \"{localGvfsPath}\"") ||
                    TryExecuteProcess("xdg-open", $"\"{localGvfsPath}\""))
                {
                    return;
                }
            }

            // 3. Fallback usando la URL SMB directamente con gio u otros clientes
            if (TryExecuteProcess("gio", $"open \"{cleanUrl}\"")) return;

            // Fallback para KDE (Dolphin / KIO)
            if (TryExecuteProcess("kioclient6", $"exec \"{fullUrl}\"") ||
                TryExecuteProcess("kioclient5", $"exec \"{fullUrl}\"") ||
                TryExecuteProcess("kioclient", $"exec \"{fullUrl}\"")) return;

            // Fallback universal con xdg-open
            if (TryExecuteProcess("xdg-open", $"\"{cleanUrl}\"")) return;

            NotifyError($"No se pudo abrir '{cleanUrl}'.");
        }

        #endregion

        #region Helpers para Linux

        private static bool MountGvfsInteractive(string url, string? pass, string domain)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "gio",
                    Arguments = $"mount \"{url}\"",
                    UseShellExecute = false,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                using var process = Process.Start(psi);
                if (process == null) return false;

                using (StreamWriter writer = process.StandardInput)
                {
                    // Responder al prompt de Domain
                    writer.WriteLine(string.IsNullOrWhiteSpace(domain) ? "WORKGROUP" : domain);
                    writer.Flush();

                    // Responder al prompt de Password
                    if (!string.IsNullOrEmpty(pass))
                    {
                        writer.WriteLine(pass);
                        writer.Flush();
                    }
                }

                if (!process.WaitForExit(4000))
                {
                    try { process.Kill(entireProcessTree: true); } catch { }
                    return false;
                }

                return process.ExitCode == 0;
            }
            catch
            {
                return false;
            }
        }

        private static string? FindActiveGvfsMount(string ip, string shareName)
        {
            try
            {
                int uid = GetCurrentUnixUid();
                string baseGvfsDir = $"/run/user/{uid}/gvfs";

                if (!Directory.Exists(baseGvfsDir))
                    return null;

                foreach (var dir in Directory.GetDirectories(baseGvfsDir))
                {
                    string dirName = Path.GetFileName(dir);

                    // El directorio tiene el formato
                    // "smb-share:server=<ip>,share=<recurso>". Comparamos los
                    // campos exactos: Contains daría falsos positivos
                    // (10.0.0.1 casaría con 10.0.0.10).
                    if (!dirName.StartsWith("smb-share:", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var fields = ParseGvfsFields(dirName);
                    if (!fields.TryGetValue("server", out var server) ||
                        !fields.TryGetValue("share", out var share))
                        continue;

                    if (server.Equals(ip, StringComparison.OrdinalIgnoreCase) &&
                        share.Equals(shareName, StringComparison.OrdinalIgnoreCase))
                    {
                        return dir;
                    }
                }
            }
            catch { }

            return null;
        }

        // Descompone "smb-share:server=10.0.0.1,share=docs" en pares clave/valor,
        // decodificando los valores URL-encoded que genera GVfs.
        private static Dictionary<string, string> ParseGvfsFields(string dirName)
        {
            var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            int colon = dirName.IndexOf(':');
            if (colon < 0)
                return fields;

            string rest = dirName[(colon + 1)..];
            foreach (var pair in rest.Split(','))
            {
                int eq = pair.IndexOf('=');
                if (eq <= 0)
                    continue;

                string key = pair[..eq].Trim();
                string value = Uri.UnescapeDataString(pair[(eq + 1)..].Trim());
                fields[key] = value;
            }

            return fields;
        }

        private static int GetCurrentUnixUid()
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "id",
                    Arguments = "-u",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                };

                using var process = Process.Start(psi);
                if (process != null)
                {
                    string output = process.StandardOutput.ReadToEnd().Trim();
                    if (int.TryParse(output, out int uid)) return uid;
                }
            }
            catch { }

            return 1000;
        }

        private static string BuildSmbUrl(string ip, string shareName, string? user, string? pass, string domain, bool includePassword)
        {
            string encodedShare = Uri.EscapeDataString(shareName.Split('|')[0].Trim());

            if (string.IsNullOrWhiteSpace(user))
            {
                return $"smb://{ip}/{encodedShare}";
            }

            string plainUser = user.Contains('\\', StringComparison.Ordinal)
                ? user[(user.LastIndexOf('\\') + 1)..]
                : user;
            string explicitDomain = "";
            if (user.Contains('\\', StringComparison.Ordinal))
                explicitDomain = user[..user.LastIndexOf('\\')];
            else if (!string.IsNullOrWhiteSpace(domain) &&
                     !domain.Equals("WORKGROUP", StringComparison.OrdinalIgnoreCase))
                explicitDomain = domain;

            string userWithDomain = string.IsNullOrWhiteSpace(explicitDomain)
                ? Uri.EscapeDataString(plainUser)
                : $"{Uri.EscapeDataString(explicitDomain)};{Uri.EscapeDataString(plainUser)}";

            if (string.IsNullOrEmpty(pass) || !includePassword)
            {
                return $"smb://{userWithDomain}@{ip}/{encodedShare}";
            }

            return $"smb://{userWithDomain}:{Uri.EscapeDataString(pass)}@{ip}/{encodedShare}";
        }

        // KIO (KDE) usa `usuario:contraseña@servidor` y no entiende el prefijo
        // `dominio;usuario` de GVfs. Codificamos también el nombre del recurso:
        // shares con espacios ("Solicitud Ciudadania") rompían la URL.
        private static string BuildKdeSmbUrl(string ip, string shareName, string? user, string? pass)
        {
            string encodedShare = Uri.EscapeDataString(shareName.Split('|')[0].Trim());

            if (string.IsNullOrWhiteSpace(user))
                return $"smb://{ip}/{encodedShare}";

            string plainUser = user.Contains('\\', StringComparison.Ordinal)
                ? user[(user.LastIndexOf('\\') + 1)..]
                : user;

            if (string.IsNullOrEmpty(pass))
                return $"smb://{Uri.EscapeDataString(plainUser)}@{ip}/{encodedShare}";

            return $"smb://{Uri.EscapeDataString(plainUser)}:{Uri.EscapeDataString(pass)}@{ip}/{encodedShare}";
        }

        private static bool TryExecuteProcess(string command, string arguments)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = command,
                    Arguments = arguments,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using var process = Process.Start(psi);
                if (process == null) return false;

                if (!process.WaitForExit(3000))
                {
                    try { process.Kill(entireProcessTree: true); } catch { }
                    return false;
                }

                return process.ExitCode == 0;
            }
            catch
            {
                return false;
            }
        }

        private static void NotifyError(string message)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            DebugConsole.WriteLine($"[SmbHelper ERROR] {message}");
            Console.ResetColor();
        }

        #endregion
    }
}*/

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SAMBA_Util.Helpers
{
    public static class SmbHelper
    {
        public static void OpenShare(string ip, string shareName, string? user, string? pass, string domain = "WORKGROUP")
        {
            try
            {
                // Limpiar el nombre por si el escáner incluye comentarios ("Youtube-Showcase|Prueba")
                string cleanShareName = shareName.Split('|')[0].Trim();
                string name = cleanShareName.Normalize(NormalizationForm.FormC);

                if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                {
                    OpenInWindows(ip, name, user, pass, domain);
                }
                else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
                {
                    OpenInMac(ip, name, user, pass, domain);
                }
                else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
                {
                    OpenInLinux(ip, name, user, pass, domain);
                }
                else
                {
                    throw new PlatformNotSupportedException("Local operating system not supported.");
                }
            }
            catch (Exception ex)
            {
                NotifyError($"Error opening the SMB share: {ex.Message}");
                throw; // Relanzamos para que NetworkView pueda mostrar el ShowErrorDialog
            }
        }

        // Comprueba el acceso real al recurso antes de abrir el gestor de
        // archivos. Sin esta comprobación, un share sin permisos provoca que
        // GNOME/KDE vuelvan a pedir la contraseña una y otra vez.
        public static (bool Allowed, string? Reason) CheckShareAccess(
            string ip, string shareName, string? user, string? pass)
        {
            string cleanShareName = shareName.Split('|')[0].Trim();
            string shareUrl = ShellHelper.Quote("//" + ip + "/" + cleanShareName);
            string protocol = ConfigManager.ClientMinProtocolOption();
            string? authFile = null;

            bool isGuest = string.IsNullOrWhiteSpace(user) ||
                           user.Equals("guest", StringComparison.OrdinalIgnoreCase);
            string effectiveUser = user ?? "";
            string effectivePass = pass ?? "";

            string authArgs;
            if (isGuest)
                authArgs = "-U %";
            else if (string.IsNullOrEmpty(effectivePass))
                authArgs = $"-U {ShellHelper.Quote(effectiveUser)}%";
            else
            {
                string credentialDomain = "";
                string credentialUser = effectiveUser;
                if (credentialUser.Contains('\\', StringComparison.Ordinal))
                {
                    credentialDomain = credentialUser[..credentialUser.LastIndexOf('\\')];
                    credentialUser = credentialUser[(credentialUser.LastIndexOf('\\') + 1)..];
                }

                authFile = ShellHelper.CreateCredentialFile(
                    credentialUser,
                    effectivePass,
                    credentialDomain);
                authArgs = $"-A {ShellHelper.Quote(authFile)}";
            }

            (int ExitCode, string Output) Run(string args)
            {
                var result = ShellHelper.Ejecutar(
                    $"smbclient {shareUrl} {args} {protocol} -c \"ls\"",
                    ShellHelper.NetworkTimeoutMs);

                return (result.ExitCode, result.Stdout + "\n" + result.Stderr);
            }

            try
            {
                var first = Run(authArgs);
                int exitCode = first.ExitCode;
                string output = first.Output;

                // macOS solo acepta el acceso invitado con el usuario explícito
                // `guest`; `-U %` le devuelve LOGON_FAILURE.
                if (isGuest && output.Contains("NT_STATUS_LOGON_FAILURE", StringComparison.Ordinal))
                {
                    var guest = Run("-U guest%");
                    exitCode = guest.ExitCode;
                    output = guest.Output;
                }

                // smbclient returns zero after a successful session and directory
                // listing. Some server implementations omit "blocks of size" or
                // "NT_STATUS_OK", so the exit code is authoritative.
                if (exitCode == ShellHelper.ExitOk)
                    return (true, null);

                if (output.Contains("blocks of size", StringComparison.Ordinal) ||
                    output.Contains("NT_STATUS_OK", StringComparison.Ordinal))
                    return (true, null);

                if (output.Contains("NT_STATUS_ACCESS_DENIED", StringComparison.Ordinal) ||
                    output.Contains("NT_STATUS_OBJECT_NAME_NOT_FOUND", StringComparison.Ordinal))
                    return (false, "AccessDenied");

                if (output.Contains("NT_STATUS_LOGON_FAILURE", StringComparison.Ordinal) ||
                    output.Contains("NT_STATUS_ACCOUNT_LOCKED_OUT", StringComparison.Ordinal))
                    return (false, "AuthenticationRejected");

                return (false, "Unavailable");
            }
            finally
            {
                ShellHelper.DeleteCredentialFile(authFile);
            }
        }

        #region Implementaciones por Plataforma

        private static void OpenInWindows(string ip, string shareName, string? user, string? pass, string domain)
        {
            string uncPath = $@"\\{ip}\{shareName}";

            if (!string.IsNullOrWhiteSpace(user))
            {
                string passwordArg = string.IsNullOrEmpty(pass) ? "\"\"" : $"\"{pass}\"";
                string fullUser = string.IsNullOrEmpty(domain) ? user : $"{domain}\\{user}";

                var netUseInfo = new ProcessStartInfo
                {
                    FileName = "net",
                    Arguments = $"use \"{uncPath}\" {passwordArg} /user:\"{fullUser}\"",
                    CreateNoWindow = true,
                    UseShellExecute = false
                };

                using var netProcess = Process.Start(netUseInfo);
                netProcess?.WaitForExit(3000);
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = uncPath,
                UseShellExecute = true
            });
        }

        private static void OpenInMac(string ip, string shareName, string? user, string? pass, string domain)
        {
            string url = BuildSmbUrl(ip, shareName, user, pass, domain, includePassword: true);

            Process.Start(new ProcessStartInfo
            {
                FileName = "open",
                Arguments = $"\"{url}\"",
                UseShellExecute = false
            });
        }

        private static void OpenInLinux(string ip, string shareName, string? user, string? pass, string domain)
        {
            string cleanUrl = BuildSmbUrl(ip, shareName, user, pass, domain, includePassword: false);
            bool isAnonymous = string.IsNullOrWhiteSpace(user) ||
                               user.Equals("guest", StringComparison.OrdinalIgnoreCase);

            string? localGvfsPath = FindActiveGvfsMount(ip, shareName);
            if ((string.IsNullOrEmpty(localGvfsPath) || !Directory.Exists(localGvfsPath)) &&
                !MountGvfs(cleanUrl, user, pass, domain, out string? mountError) &&
                !isAnonymous)
            {
                throw new InvalidOperationException(
                    string.IsNullOrWhiteSpace(mountError)
                        ? "GVfs could not mount the share with the supplied credentials."
                        : $"GVfs could not mount the share: {mountError}");
            }

            // Give gvfsd-fuse time to create /run/user/<uid>/gvfs.
            for (int i = 0; i < 12; i++)
            {
                localGvfsPath = FindActiveGvfsMount(ip, shareName);
                if (!string.IsNullOrEmpty(localGvfsPath) && Directory.Exists(localGvfsPath))
                    break;

                Thread.Sleep(250);
            }

            // Always open a local GVfs path when mounting succeeds. This avoids
            // xdg-open/desktop URI handlers routing smb:// to a web browser.
            if (!string.IsNullOrEmpty(localGvfsPath) && Directory.Exists(localGvfsPath))
            {
                if (LaunchDetached("cosmic-files", $"\"{localGvfsPath}\"") ||
                    LaunchDetached("gio", $"open \"{localGvfsPath}\"") ||
                    LaunchDetached("xdg-open", $"\"{localGvfsPath}\"") ||
                    LaunchDetached("nautilus", $"\"{localGvfsPath}\"") ||
                    LaunchDetached("dolphin", $"\"{localGvfsPath}\""))
                {
                    return;
                }
            }

            if (!isAnonymous)
            {
                throw new InvalidOperationException(
                    "The share was authenticated, but GVfs did not expose a local mount path.");
            }

            // Some GVfs installations do not expose FUSE mount paths. Open the
            // already-mounted, credential-free SMB URI with a file manager directly;
            // avoid xdg-open/gio open here because their URI handler may be a browser.
            if (LaunchDetached("cosmic-files", $"\"{cleanUrl}\"") ||
                LaunchDetached("dolphin", $"\"{cleanUrl}\"") ||
                LaunchDetached("nautilus", $"\"{cleanUrl}\"") ||
                LaunchDetached("nemo", $"\"{cleanUrl}\"") ||
                LaunchDetached("thunar", $"\"{cleanUrl}\"") ||
                LaunchDetached("kioclient6", $"exec \"{cleanUrl}\"") ||
                LaunchDetached("kioclient5", $"exec \"{cleanUrl}\"") ||
                LaunchDetached("kioclient", $"exec \"{cleanUrl}\""))
            {
                return;
            }

            throw new Exception($"Could not open '{cleanUrl}' in the file manager.");
        }

        #endregion

        #region Helpers para Linux

        private delegate void AskPasswordHandler(
            IntPtr operation,
            IntPtr message,
            IntPtr defaultUser,
            IntPtr defaultDomain,
            uint flags,
            IntPtr userData);

        private delegate void AsyncReadyHandler(
            IntPtr sourceObject,
            IntPtr asyncResult,
            IntPtr userData);

        [DllImport("libgio-2.0.so.0", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr g_file_new_for_uri(
            [MarshalAs(UnmanagedType.LPUTF8Str)] string uri);

        [DllImport("libgio-2.0.so.0", CallingConvention = CallingConvention.Cdecl)]
        private static extern void g_file_mount_enclosing_volume(
            IntPtr file,
            int flags,
            IntPtr mountOperation,
            IntPtr cancellable,
            AsyncReadyHandler callback,
            IntPtr userData);

        [DllImport("libgio-2.0.so.0", CallingConvention = CallingConvention.Cdecl)]
        private static extern int g_file_mount_enclosing_volume_finish(
            IntPtr file,
            IntPtr asyncResult,
            out IntPtr error);

        [DllImport("libgio-2.0.so.0", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr g_mount_operation_new();

        [DllImport("libgio-2.0.so.0", CallingConvention = CallingConvention.Cdecl)]
        private static extern void g_mount_operation_set_username(
            IntPtr operation,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string username);

        [DllImport("libgio-2.0.so.0", CallingConvention = CallingConvention.Cdecl)]
        private static extern void g_mount_operation_set_password(
            IntPtr operation,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string password);

        [DllImport("libgio-2.0.so.0", CallingConvention = CallingConvention.Cdecl)]
        private static extern void g_mount_operation_set_domain(
            IntPtr operation,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string domain);

        [DllImport("libgio-2.0.so.0", CallingConvention = CallingConvention.Cdecl)]
        private static extern void g_mount_operation_reply(IntPtr operation, int result);

        [DllImport("libgobject-2.0.so.0", CallingConvention = CallingConvention.Cdecl)]
        private static extern UIntPtr g_signal_connect_data(
            IntPtr instance,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string detailedSignal,
            AskPasswordHandler handler,
            IntPtr data,
            IntPtr destroyData,
            int connectFlags);

        [DllImport("libgobject-2.0.so.0", CallingConvention = CallingConvention.Cdecl)]
        private static extern void g_object_unref(IntPtr instance);

        [DllImport("libglib-2.0.so.0", CallingConvention = CallingConvention.Cdecl)]
        private static extern void g_error_free(IntPtr error);

        [DllImport("libglib-2.0.so.0", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr g_main_loop_new(IntPtr context, int isRunning);

        [DllImport("libglib-2.0.so.0", CallingConvention = CallingConvention.Cdecl)]
        private static extern void g_main_loop_run(IntPtr loop);

        [DllImport("libglib-2.0.so.0", CallingConvention = CallingConvention.Cdecl)]
        private static extern void g_main_loop_quit(IntPtr loop);

        [DllImport("libglib-2.0.so.0", CallingConvention = CallingConvention.Cdecl)]
        private static extern void g_main_loop_unref(IntPtr loop);

        [StructLayout(LayoutKind.Sequential)]
        private struct GError
        {
            public uint Domain;
            public int Code;
            public IntPtr Message;
        }

        private static string GetCredentialUsername(string user)
        {
            int separator = user.LastIndexOf('\\');
            return separator >= 0 ? user[(separator + 1)..] : user;
        }

        private static string GetCredentialDomain(string user, string domain)
        {
            int separator = user.LastIndexOf('\\');
            if (separator > 0)
                return user[..separator];

            return string.IsNullOrWhiteSpace(domain) ||
                   domain.Equals("WORKGROUP", StringComparison.OrdinalIgnoreCase)
                ? ""
                : domain;
        }

        private static bool MountGvfsWithCredentials(
            string uri,
            string user,
            string? password,
            string domain,
            out string? errorMessage)
        {
            errorMessage = null;
            IntPtr file = IntPtr.Zero;
            IntPtr operation = IntPtr.Zero;
            IntPtr error = IntPtr.Zero;
            IntPtr mainLoop = IntPtr.Zero;
            AskPasswordHandler? answerCredentials = null;
            AsyncReadyHandler? mountCompleted = null;

            try
            {
                string mountUri = uri.EndsWith("/", StringComparison.Ordinal) ? uri : uri + "/";
                file = g_file_new_for_uri(mountUri);
                operation = g_mount_operation_new();
                mainLoop = g_main_loop_new(IntPtr.Zero, 0);
                if (file == IntPtr.Zero || operation == IntPtr.Zero || mainLoop == IntPtr.Zero)
                    throw new InvalidOperationException("GIO could not initialize the SMB mount.");

                g_mount_operation_set_username(operation, GetCredentialUsername(user));
                g_mount_operation_set_password(operation, password ?? "");
                g_mount_operation_set_domain(operation, GetCredentialDomain(user, domain));

                answerCredentials = (mountOperation, _, _, _, _, _) =>
                    g_mount_operation_reply(mountOperation, 0);
                UIntPtr signalId = g_signal_connect_data(
                    operation,
                    "ask-password",
                    answerCredentials,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    0);
                if (signalId == UIntPtr.Zero)
                    throw new InvalidOperationException("GIO could not register its credential handler.");

                bool mounted = false;
                string? callbackError = null;
                mountCompleted = (sourceObject, asyncResult, _) =>
                {
                    try
                    {
                        mounted = g_file_mount_enclosing_volume_finish(
                            sourceObject,
                            asyncResult,
                            out error) != 0;
                    }
                    catch (Exception ex)
                    {
                        callbackError = ex.Message;
                    }
                    finally
                    {
                        g_main_loop_quit(mainLoop);
                    }
                };

                g_file_mount_enclosing_volume(
                    file,
                    0,
                    operation,
                    IntPtr.Zero,
                    mountCompleted,
                    IntPtr.Zero);
                g_main_loop_run(mainLoop);

                if (mounted)
                    return true;

                if (error != IntPtr.Zero)
                {
                    var nativeError = Marshal.PtrToStructure<GError>(error);
                    errorMessage = Marshal.PtrToStringUTF8(nativeError.Message);
                }
                else
                {
                    errorMessage = callbackError;
                }

                return false;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
            finally
            {
                GC.KeepAlive(answerCredentials);
                GC.KeepAlive(mountCompleted);
                if (error != IntPtr.Zero)
                    g_error_free(error);
                if (operation != IntPtr.Zero)
                    g_object_unref(operation);
                if (file != IntPtr.Zero)
                    g_object_unref(file);
                if (mainLoop != IntPtr.Zero)
                    g_main_loop_unref(mainLoop);
            }
        }

        private static bool MountGvfs(
            string uri,
            string? user,
            string? pass,
            string domain,
            out string? errorMessage)
        {
            errorMessage = null;
            bool isAnonymous = string.IsNullOrWhiteSpace(user) ||
                               user.Equals("guest", StringComparison.OrdinalIgnoreCase);

            if (!isAnonymous)
                return MountGvfsWithCredentials(uri, user!, pass, domain, out errorMessage);

            try
            {
                var psi = CreateCleanProcessStartInfo("gio", $"mount -a \"{uri}\"");
                psi.RedirectStandardInput = isAnonymous ? false : true;
                using var process = Process.Start(psi);
                if (process == null || !process.WaitForExit(4000))
                {
                    try { process?.Kill(); } catch { }
                    return false;
                }

                return process.ExitCode == 0;
            }
            catch
            {
                return false;
            }
        }
        /// <summary>
        /// Lanza procesos gráficos (Nautilus, Dolphin, gio open, xdg-open) sin matarlos por timeout
        /// y limpiando las variables de entorno del AppImage para evitar conflictos con GTK/GLib.
        /// </summary>
        private static bool LaunchDetached(string command, string arguments)
        {
            try
            {
                var psi = CreateCleanProcessStartInfo(command, arguments);
                using var process = Process.Start(psi);
                if (process == null) return false;

                // Esperamos solo 400ms para detectar si el binario NO existe o falló al arrancar de inmediato.
                // Si sigue vivo (ej. Nautilus abriendo ventana), NO lo matamos: lo dejamos correr libre.
                if (process.WaitForExit(400))
                {
                    return process.ExitCode == 0;
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        private static ProcessStartInfo CreateCleanProcessStartInfo(string command, string arguments)
        {
            var psi = new ProcessStartInfo
            {
                FileName = command,
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            // Evita que gio / nautilus (GTK4/GLib) choquen con las librerías empaquetadas en el AppImage
            psi.Environment.Remove("LD_LIBRARY_PATH");
            psi.Environment.Remove("APPDIR");
            psi.Environment.Remove("APPIMAGE");
            psi.Environment.Remove("XDG_DATA_DIRS");

            return psi;
        }

        private static string? FindActiveGvfsMount(string ip, string shareName)
        {
            try
            {
                int uid = GetCurrentUnixUid();
                string baseGvfsDir = $"/run/user/{uid}/gvfs";

                if (!Directory.Exists(baseGvfsDir))
                    return null;

                foreach (var dir in Directory.GetDirectories(baseGvfsDir))
                {
                    string dirName = Path.GetFileName(dir);

                    // El directorio tiene el formato
                    // "smb-share:server=<ip>,share=<recurso>". Comparamos los
                    // campos exactos: Contains daría falsos positivos
                    // (10.0.0.1 casaría con 10.0.0.10).
                    if (!dirName.StartsWith("smb-share:", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var fields = ParseGvfsFields(dirName);
                    if (!fields.TryGetValue("server", out var server) ||
                        !fields.TryGetValue("share", out var share))
                        continue;

                    if (server.Equals(ip, StringComparison.OrdinalIgnoreCase) &&
                        share.Equals(shareName, StringComparison.OrdinalIgnoreCase))
                    {
                        return dir;
                    }
                }
            }
            catch { }

            return null;
        }

        // Descompone "smb-share:server=10.0.0.1,share=docs" en pares clave/valor,
        // decodificando los valores URL-encoded que genera GVfs.
        private static Dictionary<string, string> ParseGvfsFields(string dirName)
        {
            var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            int colon = dirName.IndexOf(':');
            if (colon < 0)
                return fields;

            string rest = dirName[(colon + 1)..];
            foreach (var pair in rest.Split(','))
            {
                int eq = pair.IndexOf('=');
                if (eq <= 0)
                    continue;

                string key = pair[..eq].Trim();
                string value = Uri.UnescapeDataString(pair[(eq + 1)..].Trim());
                fields[key] = value;
            }

            return fields;
        }

        private static int GetCurrentUnixUid()
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "id",
                    Arguments = "-u",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                };

                using var process = Process.Start(psi);
                if (process != null)
                {
                    string output = process.StandardOutput.ReadToEnd().Trim();
                    if (int.TryParse(output, out int uid)) return uid;
                }
            }
            catch { }

            return 1000;
        }

        private static string BuildSmbUrl(string ip, string shareName, string? user, string? pass, string domain, bool includePassword)
        {
            string encodedShare = Uri.EscapeDataString(shareName.Split('|')[0].Trim());

            if (string.IsNullOrWhiteSpace(user))
            {
                return $"smb://{ip}/{encodedShare}";
            }

            string plainUser = user.Contains('\\', StringComparison.Ordinal)
                ? user[(user.LastIndexOf('\\') + 1)..]
                : user;
            string explicitDomain = "";
            if (user.Contains('\\', StringComparison.Ordinal))
                explicitDomain = user[..user.LastIndexOf('\\')];
            else if (!string.IsNullOrWhiteSpace(domain) &&
                     !domain.Equals("WORKGROUP", StringComparison.OrdinalIgnoreCase))
                explicitDomain = domain;

            string userWithDomain = string.IsNullOrWhiteSpace(explicitDomain)
                ? Uri.EscapeDataString(plainUser)
                : $"{Uri.EscapeDataString(explicitDomain)};{Uri.EscapeDataString(plainUser)}";

            if (string.IsNullOrEmpty(pass) || !includePassword)
            {
                return $"smb://{userWithDomain}@{ip}/{encodedShare}";
            }

            return $"smb://{userWithDomain}:{Uri.EscapeDataString(pass)}@{ip}/{encodedShare}";
        }

        // KIO (KDE) usa `usuario:contraseña@servidor` y no entiende el prefijo
        // `dominio;usuario` de GVfs. Codificamos también el nombre del recurso:
        // shares con espacios ("Solicitud Ciudadania") rompían la URL.
        private static string BuildKdeSmbUrl(string ip, string shareName, string? user, string? pass)
        {
            string encodedShare = Uri.EscapeDataString(shareName.Split('|')[0].Trim());

            if (string.IsNullOrWhiteSpace(user))
                return $"smb://{ip}/{encodedShare}";

            string plainUser = user.Contains('\\', StringComparison.Ordinal)
                ? user[(user.LastIndexOf('\\') + 1)..]
                : user;

            if (string.IsNullOrEmpty(pass))
                return $"smb://{Uri.EscapeDataString(plainUser)}@{ip}/{encodedShare}";

            return $"smb://{Uri.EscapeDataString(plainUser)}:{Uri.EscapeDataString(pass)}@{ip}/{encodedShare}";
        }

        private static void NotifyError(string message)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            DebugConsole.WriteLine($"[SmbHelper ERROR] {message}");
            Console.ResetColor();
        }

        #endregion
    }
}