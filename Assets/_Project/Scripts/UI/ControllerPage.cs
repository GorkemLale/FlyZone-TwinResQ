using System;
using System.Collections.Generic;
using FlyZone.Core;
using FlyZone.Core.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace FlyZone.UI.Missions
{
    /// <summary>
    /// The Controller page inside the settings menu: interactive rebinding for joystick and gamepad axes/buttons,
    /// per-axis inversion, live axis/button readouts (even in the garage and while paused in flight), and default reset.
    /// Keeps its own private <see cref="InputActionMap"/> so it never touches keyboard bindings or interferes with
    /// <c>FlightInput</c>.
    /// </summary>
    internal sealed class ControllerPage : IDisposable
    {
        const float RebindMagnitudeThreshold = 0.4f;
        const float AxisMatchWaitSeconds = 0.15f;

        sealed class ControlRow
        {
            public ControllerControl Control;
            public Label Label;
            public Label Binding;
            public Label Value;
            public VisualElement Fill;
            public VisualElement Dot;
            public Button SetButton;
            public Button InvertButton;
        }

        InputActionMap previewMap;
        readonly Dictionary<ControllerControl, InputAction> actions = new Dictionary<ControllerControl, InputAction>();
        readonly List<ControlRow> rows = new List<ControlRow>();
        Label statusLabel;
        Button resetButton;

        InputActionRebindingExtensions.RebindingOperation activeRebind;
        ControllerControl? listening;
        ControllerScheme? lastScheme;
        Joystick lastJoystick;
        Gamepad lastGamepad;
        bool active;
        int rebindEndedFrame = -1;
        Action onChanged;

        public bool IsRebinding => listening.HasValue;
        public bool RebindEndedThisFrame => rebindEndedFrame == Time.frameCount;

        public void Init(Action redrawCallback)
        {
            onChanged = redrawCallback;
            if (previewMap != null) return;

            previewMap = new InputActionMap("ControllerPreview");
            foreach (ControllerControl control in ControllerSettings.All)
            {
                bool isAxis = ControllerSettings.IsAxis(control);
                InputAction action = previewMap.AddAction(
                    ControllerSettings.ActionName(control),
                    type: isAxis ? InputActionType.Value : InputActionType.Button);
                action.expectedControlType = isAxis ? "Axis" : "Button";
                if (isAxis) action.wantsInitialStateCheck = true;

                foreach (ControllerScheme scheme in ControllerSettings.Schemes)
                    foreach (string path in ControllerSettings.DefaultPaths(control, scheme))
                        action.AddBinding(path: path, groups: ControllerSettings.SchemeName(scheme),
                            processors: ControllerSettings.DefaultProcessors(control, scheme));

                actions[control] = action;
            }

            SyncOverrides();
        }

        public void BindUi(VisualElement panel, Action<VisualElement, Action<int>> addRow)
        {
            rows.Clear();
            statusLabel = panel.Q<Label>("controller-status");
            resetButton = panel.Q<Button>("ctrl-defaults");
            if (statusLabel == null || resetButton == null) return;

            foreach (ControllerControl control in ControllerSettings.All)
            {
                string key = ControlKey(control);
                var rowEl = panel.Q("row-ctrl-" + key);
                var setBtn = panel.Q<Button>("set-ctrl-" + key);
                var invBtn = panel.Q<Button>("inv-ctrl-" + key);

                var row = new ControlRow
                {
                    Control = control,
                    Label = panel.Q<Label>("label-ctrl-" + key),
                    Binding = panel.Q<Label>("bind-ctrl-" + key),
                    Value = panel.Q<Label>("val-ctrl-" + key),
                    Fill = panel.Q("fill-ctrl-" + key),
                    Dot = panel.Q("dot-ctrl-" + key),
                    SetButton = setBtn,
                    InvertButton = invBtn,
                };
                rows.Add(row);

                ControllerControl target = control;
                if (setBtn != null)
                {
                    setBtn.focusable = false;
                    setBtn.clicked += () => StartRebind(target);
                }

                if (invBtn != null)
                {
                    invBtn.focusable = false;
                    invBtn.clicked += () =>
                    {
                        ControllerSettings.SetInverted(target, !ControllerSettings.Inverted(target));
                        Redraw();
                    };
                }

                bool isAxis = ControllerSettings.IsAxis(target);
                addRow(rowEl, step =>
                {
                    if (step == 0) StartRebind(target);
                    else if (isAxis)
                    {
                        ControllerSettings.SetInverted(target, step > 0);
                        Redraw();
                    }
                });
            }

            resetButton.focusable = false;
            resetButton.clicked += ResetToDefaults;
            addRow(resetButton, step =>
            {
                if (step == 0) ResetToDefaults();
            });
        }

        public void SetActive(bool isActive)
        {
            active = isActive;
            if (!active) CancelRebind();
            if (previewMap == null) return;
            if (active && !IsRebinding) previewMap.Enable();
            else previewMap.Disable();
        }

        public void SyncOverrides()
        {
            if (previewMap == null) return;
            foreach (ControllerControl control in ControllerSettings.All)
            {
                if (!actions.TryGetValue(control, out InputAction action)) continue;
                foreach (ControllerScheme scheme in ControllerSettings.Schemes)
                {
                    string group = ControllerSettings.SchemeName(scheme);
                    string path = ControllerSettings.BindingOverride(control, scheme);
                    if (string.IsNullOrEmpty(path))
                        action.RemoveBindingOverride(InputBinding.MaskByGroup(group));
                    else
                        action.ApplyBindingOverride(new InputBinding { groups = group, overridePath = path });
                }
            }
        }

        public void StartRebind(ControllerControl control)
        {
            if (listening == control)
            {
                CancelRebind();
                return;
            }

            CancelRebind();
            Init(onChanged);
            if (!actions.TryGetValue(control, out InputAction action)) return;

            previewMap.Disable();
            listening = control;

            var op = action.PerformInteractiveRebinding()
                .WithControlsHavingToMatchPath("<Joystick>")
                .WithControlsHavingToMatchPath("<Gamepad>")
                .WithCancelingThrough("<Keyboard>/escape")
                .WithMagnitudeHavingToBeGreaterThan(RebindMagnitudeThreshold)
                .WithMatchingEventsBeingSuppressed(true)
                .WithActionEventNotificationsBeingSuppressed(true);

            if (ControllerSettings.IsAxis(control))
            {
                op.WithExpectedControlType("Axis")
                    .WithControlsExcluding("*/<Button>")
                    .WithControlsExcluding("*/*/<Button>")
                    .OnMatchWaitForAnother(AxisMatchWaitSeconds);
            }
            else
            {
                op.WithExpectedControlType("Button")
                    .WithControlsExcluding("<Gamepad>/leftStick/*")
                    .WithControlsExcluding("<Gamepad>/rightStick/*")
                    .WithControlsExcluding("<Joystick>/stick/*");
            }

            activeRebind = op
                .OnApplyBinding((rebind, path) =>
                {
                    if (string.IsNullOrEmpty(path)) return;
                    ControllerScheme scheme = rebind.selectedControl?.device is Gamepad
                        ? ControllerScheme.Gamepad
                        : ControllerScheme.Joystick;
                    lastScheme = scheme;
                    ControllerSettings.SetBinding(control, scheme, path);
                })
                .OnComplete(FinishRebind)
                .OnCancel(FinishRebind)
                .Start();

            onChanged?.Invoke();
        }

        public void CancelRebind()
        {
            if (activeRebind != null)
            {
                activeRebind.Cancel();
                return;
            }

            if (listening.HasValue)
            {
                listening = null;
                if (active && previewMap != null) previewMap.Enable();
                onChanged?.Invoke();
            }
        }

        public void ResetToDefaults()
        {
            CancelRebind();
            ControllerSettings.ResetToDefaults();
            SyncOverrides();
            Redraw();
        }

        public void Tick()
        {
            if (Joystick.current != lastJoystick || Gamepad.current != lastGamepad)
            {
                lastJoystick = Joystick.current;
                lastGamepad = Gamepad.current;
                Redraw();
            }

            UpdateLive();
        }

        public void Redraw()
        {
            if (statusLabel == null) return;
            lastJoystick = Joystick.current;
            lastGamepad = Gamepad.current;

            ControllerScheme scheme = DisplayScheme();
            statusLabel.text = SettingsViewModel.ControllerStatus(listening, ConnectedDeviceName(scheme));
            statusLabel.EnableInClassList("is-listening", listening.HasValue);

            foreach (ControlRow row in rows)
            {
                bool isListening = listening == row.Control;
                if (row.Label != null) row.Label.text = SettingsViewModel.ControllerLabel(row.Control);
                if (row.Binding != null)
                {
                    row.Binding.text = isListening
                        ? SettingsViewModel.ControllerWaiting
                        : FormatBinding(ControllerSettings.EffectivePath(row.Control, scheme));
                    row.Binding.EnableInClassList("is-listening", isListening);
                }

                if (row.SetButton != null)
                {
                    row.SetButton.text = isListening ? SettingsViewModel.ControllerCancel : SettingsViewModel.ControllerSet;
                    row.SetButton.EnableInClassList("is-listening", isListening);
                }

                if (row.InvertButton != null)
                {
                    row.InvertButton.text = SettingsViewModel.ControllerInvert;
                    row.InvertButton.EnableInClassList("is-selected", ControllerSettings.Inverted(row.Control));
                }
            }

            if (resetButton != null) resetButton.text = SettingsViewModel.ControllerReset;
            UpdateLive();
        }

        public void Dispose()
        {
            CancelRebind();
            if (previewMap != null)
            {
                previewMap.Disable();
                previewMap.Dispose();
                previewMap = null;
            }

            actions.Clear();
        }

        void FinishRebind(InputActionRebindingExtensions.RebindingOperation op)
        {
            rebindEndedFrame = Time.frameCount;
            listening = null;
            if (activeRebind == op) activeRebind = null;
            op?.Dispose();
            if (active && previewMap != null) previewMap.Enable();
            onChanged?.Invoke();
        }

        void UpdateLive()
        {
            bool running = previewMap != null && previewMap.enabled;
            foreach (ControlRow row in rows)
            {
                actions.TryGetValue(row.Control, out InputAction action);
                bool connected = running && action != null && action.controls.Count > 0;

                if (ControllerSettings.IsAxis(row.Control))
                {
                    float value = connected ? ControllerSettings.PreviewAxis(row.Control, action.ReadValue<float>()) : 0f;
                    if (row.Control == ControllerControl.Throttle)
                    {
                        if (row.Fill != null)
                        {
                            row.Fill.style.left = Length.Percent(0f);
                            row.Fill.style.width = Length.Percent(SettingsViewModel.ThrottleBar(value));
                        }

                        if (row.Value != null)
                            row.Value.text = connected ? SettingsViewModel.ThrottlePercent(value) : "—";
                    }
                    else
                    {
                        if (row.Fill != null)
                        {
                            var (left, width) = SettingsViewModel.CenteredBar(value);
                            row.Fill.style.left = Length.Percent(left);
                            row.Fill.style.width = Length.Percent(width);
                        }

                        if (row.Value != null)
                            row.Value.text = connected ? SettingsViewModel.AxisPercent(value) : "—";
                    }
                }
                else if (row.Dot != null)
                {
                    bool pressed = connected && action.IsPressed();
                    row.Dot.EnableInClassList("is-pressed", pressed);
                }
            }
        }

        ControllerScheme DisplayScheme()
        {
            if (lastScheme.HasValue && IsConnected(lastScheme.Value)) return lastScheme.Value;
            if (Joystick.current != null) return ControllerScheme.Joystick;
            if (Gamepad.current != null) return ControllerScheme.Gamepad;
            if (lastScheme.HasValue) return lastScheme.Value;
            return ControllerScheme.Joystick;
        }

        static bool IsConnected(ControllerScheme scheme) =>
            scheme == ControllerScheme.Gamepad ? Gamepad.current != null : Joystick.current != null;

        static string ConnectedDeviceName(ControllerScheme scheme)
        {
            InputDevice device = scheme == ControllerScheme.Gamepad ? (InputDevice)Gamepad.current : Joystick.current;
            device ??= (InputDevice)Joystick.current ?? Gamepad.current;
            return device != null ? device.displayName : null;
        }

        static string FormatBinding(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            string readable = InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
            return Loc.Isolate(string.IsNullOrEmpty(readable) ? path : readable);
        }

        static string ControlKey(ControllerControl control) => control.ToString().ToLowerInvariant();
    }
}
