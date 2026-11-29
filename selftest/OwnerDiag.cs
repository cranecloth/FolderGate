using System;
using System.IO;
using System.Security.Principal;
using System.Security.AccessControl;

namespace FolderGateOwnerDiag
{
    internal static class OwnerDiag
    {
        private static void Main()
        {
            var id = WindowsIdentity.GetCurrent();
            Console.WriteLine("User : " + id.Name);
            Console.WriteLine("SID  : " + id.User);
            Console.WriteLine("IsInRole(Admin): " + new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator));
            Console.WriteLine("Groups:");
            foreach (var g in id.Groups) Console.WriteLine("  " + g.Value);

            string[] paths = {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Path.GetTempPath(),
                @"E:\workBuddyFolder\FolderGate"
            };
            foreach (var p in paths)
            {
                Console.WriteLine();
                Console.WriteLine("Path : " + p);
                try
                {
                    var sec = Directory.GetAccessControl(p);
                    var owner = sec.GetOwner(typeof(SecurityIdentifier)) as SecurityIdentifier;
                    Console.WriteLine("Owner: " + owner + " (" + Translate(owner) + ")");
                    Console.WriteLine("Owner==User: " + (owner == id.User));
                    bool inGroups = false;
                    foreach (var g in id.Groups) if (g == owner) { inGroups = true; break; }
                    Console.WriteLine("Owner in Groups: " + inGroups);
                    // 真实能力探测：把读到的安全描述符原样写回
                    try { Directory.SetAccessControl(p, sec); Console.WriteLine("CanWriteDacl: TRUE"); }
                    catch (Exception ex) { Console.WriteLine("CanWriteDacl: FALSE - " + ex.GetType().Name + " " + ex.Message); }
                }
                catch (Exception ex) { Console.WriteLine("ERROR: " + ex.Message); }
            }
        }

        private static string Translate(SecurityIdentifier sid)
        {
            try { return sid.Translate(typeof(NTAccount)).Value; } catch { return "(无法翻译)"; }
        }
    }
}
