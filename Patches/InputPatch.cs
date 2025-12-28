using HarmonyLib;
using UnityEngine;
using UnityEngine.Experimental.Input;
using System.Reflection;

namespace MouseControl.Patches;

[HarmonyPatch(typeof(InputManager))]
public static class InputPatch
{
    private static Vector2 dragStartPos;
    private static bool isLeftDragging = false;
    private static bool isRightDragging = false;
    private static bool hasExceededThreshold = false;

    private static readonly FieldInfo f_CursorRootRect = AccessTools.Field(typeof(CursorManager), "CursorRootRect");

    private const float DRAG_THRESHOLD = 20f;
    private const float MAX_DRAG_DIST = 200f;

    [HarmonyPatch("Update")]
    [HarmonyPrefix]
    static void Prefix_Update(InputManager __instance)
    {
        var mouse = Mouse.current;
        if (mouse == null) return;

        bool isUIShowing = false;
        if (CursorManager.Instance != null)
        {
            var cursorRect = (RectTransform)f_CursorRootRect.GetValue(CursorManager.Instance);
            if (cursorRect != null && cursorRect.gameObject.activeSelf) isUIShowing = true;
        }

        // ==================== 左键逻辑 ====================
        if (mouse.leftButton.wasPressedThisFrame)
        {
            dragStartPos = mouse.position.ReadValue();
            isLeftDragging = true;
            hasExceededThreshold = false;
        }

        if (isLeftDragging && mouse.leftButton.isPressed)
        {
            ProcessDragging(__instance, mouse.position.ReadValue(), isUIShowing, false);
        }

        if (isLeftDragging && mouse.leftButton.wasReleasedThisFrame)
        {
            isLeftDragging = false;
            HandleRelease(__instance, isUIShowing, false);
        }

        // ==================== 右键逻辑：核心修改 ====================
        if (mouse.rightButton.wasPressedThisFrame)
        {
            dragStartPos = mouse.position.ReadValue();
            isRightDragging = true;
            hasExceededThreshold = false;

            // --- 新增：按下瞬间立即开始蓄力 ---
            if (!isUIShowing && PlayerBase.Instance != null)
            {
                Traverse.Create(__instance).Method("AttackButton_Down").GetValue();
            }
        }

        if (isRightDragging && mouse.rightButton.isPressed)
        {
            ProcessDragging(__instance, mouse.position.ReadValue(), isUIShowing, true);
        }

        if (isRightDragging && mouse.rightButton.wasReleasedThisFrame)
        {
            isRightDragging = false;
            HandleRelease(__instance, isUIShowing, true);
        }
    }

    private static void ProcessDragging(InputManager im, Vector2 currentPos, bool isUIShowing, bool isAttackMode)
    {
        float dist = Vector2.Distance(currentPos, dragStartPos);

        // 只要在非 UI 模式下，右键按住时就保持 GamePad 模式以确保方向有效
        if (!isUIShowing && isAttackMode)
        {
            im.inputmode = InputManager.InputMode.GamePad;
        }

        if (dist > DRAG_THRESHOLD)
        {
            hasExceededThreshold = true;

            if (!isUIShowing)
            {
                im.inputmode = InputManager.InputMode.GamePad;
                Vector2 dragVec = currentPos - dragStartPos;
                Vector2 stickValue = -dragVec / MAX_DRAG_DIST;
                if (stickValue.magnitude > 1f) stickValue.Normalize();

                im.LeftStickValue = stickValue;
                im.LeftStick_X = stickValue.x;
                im.LeftStick_Y = stickValue.y;

                if (PlayerBase.Instance != null)
                {
                    if (isAttackMode)
                    {
                        // 右键拖动中（AttackButton_Down 已经在按下时调用过了）
                    }
                    else
                    {
                        // 左键拖动：只移动不蓄力
                        if (stickValue != Vector2.zero)
                        {
                            Vector2 aimVec = MainManager.GetAimVec(Vector2.zero, stickValue);
                            PlayerBase.Instance.ChargingMove(aimVec);
                            PlayerBase.Instance.ChargeMoveSpeed = 1f;
                        }
                    }
                }
            }
        }
    }

    private static void HandleRelease(InputManager im, bool isUIShowing, bool isAttackMode)
    {
        if (isUIShowing)
        {
            AccessTools.Method(typeof(CursorManager), "GamePadButtonControll_Update")?.Invoke(CursorManager.Instance, null);
        }
        else
        {
            if (isAttackMode)
            {
                // 右键松开：无论有没有移动，都触发 Up 来完成射击
                Traverse.Create(im).Method("AttackButton_Up").GetValue();

                if (hasExceededThreshold)
                {
                    SimulateJump(im); // 只有拖拽后松开才附加跳跃（弹射）
                }
            }
            else
            {
                // 左键松开逻辑
                if (hasExceededThreshold)
                {
                    SimulateJump(im);
                }
                else
                {
                    // 左键单点判定
                    if (PlayerBase.Instance != null && PlayerBase.Instance.b_Grounded)
                        SimulateJump(im);
                    else
                        SimulateAttack(im);
                }
            }
        }

        im.LeftStickValue = Vector2.zero;
        im.LeftStick_X = 0f;
        im.LeftStick_Y = 0f;
    }

    private static void SimulateJump(InputManager im)
    {
        Traverse.Create(im).Method("JumpButton_Down").GetValue();
        Traverse.Create(im).Method("JumpButton_Up").GetValue();
    }

    private static void SimulateAttack(InputManager im)
    {
        Traverse.Create(im).Method("AttackButton_Down").GetValue();
        Traverse.Create(im).Method("AttackButton_Up").GetValue();
    }

    [HarmonyPatch("Keyboard_Update")][HarmonyPrefix] static bool Prefix_Keyboard() => !isLeftDragging && !isRightDragging;
    [HarmonyPatch("LeftStickInput")][HarmonyPrefix] static bool Prefix_LeftStick() => !isLeftDragging && !isRightDragging;
}