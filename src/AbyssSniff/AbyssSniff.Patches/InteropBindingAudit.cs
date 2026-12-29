using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime;
using Project.Nether.FloorSelection;

namespace AbyssSniff.Patches;

internal static class InteropBindingAudit
{
	internal static void Initialize()
	{
		Plugin.WarnBoth("[InteropAudit] Project assembly loaded from '" + typeof(NetherModel).Assembly.Location + "'");
		Type[] array = new Type[3]
		{
			typeof(NetherModel),
			typeof(NetherFloorModel),
			typeof(SubViewController)
		};
		foreach (Type type in array)
		{
			try
			{
				RuntimeHelpers.RunClassConstructor(type.TypeHandle);
				int num = 0;
				int num2 = 0;
				FieldInfo[] fields = type.GetFields(BindingFlags.Static | BindingFlags.NonPublic);
				foreach (FieldInfo fieldInfo in fields)
				{
					if (fieldInfo.Name.StartsWith("NativeMethodInfoPtr_"))
					{
						num2++;
						IntPtr intPtr = (IntPtr)fieldInfo.GetValue(null);
						IntPtr intPtr2 = ((intPtr == IntPtr.Zero) ? IntPtr.Zero : IL2CPP.il2cpp_method_get_return_type(intPtr));
						bool flag = intPtr2 == IntPtr.Zero || Marshal.ReadIntPtr(intPtr) == IntPtr.Zero;
						if (flag)
						{
							num++;
						}
						if (flag || fieldInfo.Name.Contains("OnFloorClickedEventAsync") || fieldInfo.Name.Contains("get_StatusType") || fieldInfo.Name.Contains("get_CurrentFloorModel"))
						{
							Plugin.WarnBoth($"[InteropAudit] {type.FullName}.{fieldInfo.Name} valid={!flag} nativeName='{((intPtr == IntPtr.Zero) ? "null" : IL2CPP.il2cpp_method_get_name_(intPtr))}' returnType=0x{intPtr2.ToInt64():X}");
						}
					}
				}
				Plugin.WarnBoth($"[InteropAudit] SUMMARY {type.FullName} invalid={num}/{num2}");
			}
			catch (Exception ex)
			{
				Plugin.ErrorBoth("[InteropAudit] " + ex);
			}
		}
	}
}
