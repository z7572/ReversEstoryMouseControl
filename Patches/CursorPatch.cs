using HarmonyLib;
using System.Reflection;
using UnityEngine;
using UnityEngine.Experimental.Input;

namespace MouseControl.Patches;

[HarmonyPatch(typeof(CursorManager))]
public static class CursorPatch
{
    private static readonly FieldInfo f_CursorRootRect = AccessTools.Field(typeof(CursorManager), "CursorRootRect");
    private static readonly FieldInfo f_isCursorMove = AccessTools.Field(typeof(CursorManager), "isCursorMove");

    private static Vector2 lastMousePos;
    private static bool isMouseControlled = false;
    private static bool lastActiveState = false; // 用于记录上一帧的开启状态

    [HarmonyPatch("Update")]
    [HarmonyPrefix]
    static void Prefix_Update(CursorManager __instance)
    {
        var mouse = Mouse.current;
        var keyboard = Keyboard.current;
        if (mouse == null || keyboard == null) return;

        RectTransform cursorRect = (RectTransform)f_CursorRootRect.GetValue(__instance);
        bool isGameCursorActive = cursorRect != null && cursorRect.gameObject.activeSelf;

        // 1. 显隐控制与开启瞬间的坐标同步
        if (isGameCursorActive)
        {
            // 如果是“刚开启”的第一帧
            if (!lastActiveState)
            {
                SyncPositionWithMouse(cursorRect);
                isMouseControlled = true; // 开启时默认进入鼠标模式
                lastMousePos = mouse.position.ReadValue();
            }

            // 只要游戏光标显示，就隐藏系统指针
            if (Cursor.visible) Cursor.visible = false;
            if (Cursor.lockState != CursorLockMode.Confined) Cursor.lockState = CursorLockMode.Confined;
        }
        else
        {
            // 游戏光标消失，恢复系统指针
            if (!Cursor.visible) Cursor.visible = true;
            if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;

            isMouseControlled = false;
            lastActiveState = false; // 重置状态
            return;
        }

        lastActiveState = isGameCursorActive;

        // 2. 模式切换逻辑
        Vector2 currentMousePos = mouse.position.ReadValue();
        if (Vector2.Distance(currentMousePos, lastMousePos) > 1.0f)
        {
            isMouseControlled = true;
            lastMousePos = currentMousePos;
        }

        if (keyboard.anyKey.isPressed)
        {
            isMouseControlled = false;
        }

        // 3. 鼠标模式下的点击模拟
        if (isMouseControlled)
        {
            if (mouse.leftButton.wasPressedThisFrame)
                AccessTools.Method(typeof(CursorManager), "SubmitPush_Down")?.Invoke(__instance, null);
            if (mouse.leftButton.wasReleasedThisFrame)
                AccessTools.Method(typeof(CursorManager), "SubmitPush_Up")?.Invoke(__instance, null);
        }
    }

    [HarmonyPatch("CursorMove")]
    [HarmonyPrefix]
    static bool Prefix_CursorMove(CursorManager __instance)
    {
        if (!isMouseControlled) return true;

        RectTransform cursorRect = (RectTransform)f_CursorRootRect.GetValue(__instance);
        if (cursorRect != null)
        {
            SyncPositionWithMouse(cursorRect);
            // 恢复原版旋转动画
            cursorRect.transform.Rotate(0f, 0f, 1f);
            // 维持动画状态机活跃
            f_isCursorMove.SetValue(__instance, true);
        }
        return false;
    }

    [HarmonyPatch("CursorSnap")]
    [HarmonyPrefix]
    static bool Prefix_CursorSnap() => !isMouseControlled;

    private static void SyncPositionWithMouse(RectTransform cursorRect)
    {
        if (cursorRect == null) return;
        Canvas canvas = cursorRect.GetComponentInParent<Canvas>();
        if (canvas == null) return;

        Vector2 mousePos = Mouse.current.position.ReadValue();
        RectTransform parentRect = cursorRect.parent as RectTransform;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
            parentRect,
            mousePos,
            canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera,
            out Vector2 localPoint))
        {
            cursorRect.anchoredPosition = localPoint;
        }
    }
}