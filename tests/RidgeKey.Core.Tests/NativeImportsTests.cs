using System.Reflection;
using System.Runtime.InteropServices;
using RidgeKey.App;
using Xunit;

namespace RidgeKey.Core.Tests
{
    public sealed class NativeImportsTests
    {
        // Regression: GetModuleHandle was imported from user32.dll, which threw
        // EntryPointNotFoundException the first time the lock tried to install the keyboard hook.
        [Fact]
        public void EveryDllImport_ResolvesToAnExistingEntryPoint()
        {
            MethodInfo[] methods = typeof(Native).GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            int checkedCount = 0;
            foreach (MethodInfo method in methods)
            {
                if (method.GetCustomAttribute<DllImportAttribute>() == null)
                {
                    continue;
                }

                // Throws EntryPointNotFoundException / DllNotFoundException when the import is wrong.
                Marshal.Prelink(method);
                checkedCount++;
            }

            Assert.True(checkedCount > 0);
        }

        [Fact]
        public void KeyboardHook_InstallsAndUninstalls()
        {
            using (var hook = new KeyboardHook())
            {
                Assert.True(hook.Install());
                hook.Uninstall();
            }
        }
    }
}
