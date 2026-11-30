using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SameShore
{
    /// <summary>Components on a grabbable object that react to the controller trigger while it is held.</summary>
    public interface IVRUsable
    {
        void OnUse(VRHand hand);
    }

    /// <summary>Objects with their own physical button, pressed with A / X while held (torch, phone shutter).</summary>
    public interface IVRPressable
    {
        void OnPress(VRHand hand);
    }
}
