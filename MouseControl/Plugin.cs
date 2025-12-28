using BepInEx;
using HarmonyLib;
using System.Reflection;

namespace MouseControl;

[BepInPlugin("z7572.MouseControl", "Mouse Control", "1.0")]
public class MouseControl : BaseUnityPlugin
{
    void Awake()
    {
        Harmony.CreateAndPatchAll(Assembly.GetExecutingAssembly());
        Logger.LogInfo("Mouse Control Initialized using New Input System.");
    }
}