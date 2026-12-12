---
name: dotnet-winforms
description: Windows Forms lifecycle, layout, painting, UI threading, and testing in C# or Visual Basic .NET.
---

# Windows Forms development

## Establish the project context

- Identify the actual language, target frameworks, platform architecture, and project format from the project files. Use the existing language and conventions; do not convert VB.NET to C# or migrate frameworks without a request.
- Inspect the application entry point, designer partial classes, resources, existing controls, and UI conventions before changing code.
- Confirm API availability for every target. Do not copy modern .NET startup APIs or Windows-only APIs into targets where they are unavailable. Preserve existing .NET Framework application configuration and VB Application Framework startup behavior.
- Keep generated designer code, resource names, component initialization order and designer serialization compatible with the project's tooling. Put runtime behavior in the user-maintained partial class; edit designer files deliberately when a layout change requires it.

## Control lifetime and event handling

- Understand handle creation, recreation, disposal, parent changes and initialization order. Do not assume that a constructor runs with a created window handle or initialized child controls.
- Avoid accessing disposed controls, leaking event subscriptions to longer-lived objects, or retaining timers and native resources after disposal. Follow the existing Dispose pattern and ownership boundaries.
- Keep runtime-only properties from being serialized by the designer when appropriate; use the relevant component-model attributes and test design-time behavior.
- Do not depend on a single Load, Shown, HandleCreated or Resize event for state that must survive handle recreation or repeated layout.

## Layout and scaling

- Prefer appropriate Dock, Anchor, AutoSize, layout panels, padding and margins to fragile absolute positioning. Respect minimum sizes, right-to-left layouts and tab order.
- Use SuspendLayout and ResumeLayout with balanced scopes when making related changes. Avoid layout loops and unnecessary invalidation.
- Respect the existing AutoScaleMode, font inheritance and DPI-awareness settings. Do not apply a second manual scaling pass to already-scaled coordinates. Validate multiple DPI settings and resizing behavior, including mixed-DPI displays where relevant.
- Preserve keyboard navigation, focus cues, mnemonics, accessible names and disabled states. Test with long text and non-default system fonts.

## UI threading and asynchronous operations

- Access controls only on their owning UI thread. Await asynchronous I/O instead of blocking the message pump. Offload CPU-bound work when appropriate and marshal subsequent UI updates back to the UI thread.
- Choose a marshaling mechanism supported by the target framework: Control.Invoke or BeginInvoke when a valid handle and message loop exist, or a supported asynchronous alternative on newer targets.
- InvokeRequired can return false before a handle exists; do not treat it alone as proof that cross-thread access is safe. Arrange initialization and shutdown so worker callbacks cannot target a destroyed or uncreated handle.
- Keep event-handler exceptions observable, use cancellation for long-running work, and avoid synchronous waits on tasks that need the UI thread.

## Painting, themes and native integration

- For custom painting, respect the control's painting contract, clipping, bounds, DPI and state. Use Invalidate for redraw requests; avoid calling paint handlers directly.
- Dispose owned pens, brushes, paths, fonts, bitmaps and device contexts. Do not dispose borrowed PaintEventArgs.Graphics, shared system resources or caller-owned objects.
- Use suitable buffering for custom-painted controls when needed; avoid disabling redraw or globally changing native styles as a substitute for diagnosing flicker.
- Test normal, hovered, focused, pressed, selected, disabled and read-only states where applicable. Preserve system accessibility and high-contrast behavior. Native controls may require different treatment from owner-drawn controls.
- For interop, verify message semantics, pointer-sized types, structure layout, ownership, and handle recreation on x86 and x64. Keep native calls localized and do not assume every Windows version implements a feature.

## Validation

- Build the actual supported targets and exercise designer loading on Windows when relevant.
- Test pure behavior independently of controls. Run UI-affine tests on an STA thread with the appropriate message pump for the tested operations; ensure controls are disposed on the owning thread.
- Cover focus, enabled and disabled states, repeated initialization, resize, DPI, disposal, asynchronous cancellation, and handle recreation where relevant. Avoid relying on arbitrary sleeps or pixel-perfect screenshots across environments.
- Report which Windows runtime, DPI settings, designer checks and tests were actually exercised; compilation alone does not establish visual correctness.

## References

- https://learn.microsoft.com/dotnet/desktop/winforms/
- https://learn.microsoft.com/dotnet/desktop/winforms/controls/how-to-make-thread-safe-calls
- https://learn.microsoft.com/dotnet/desktop/winforms/high-dpi-support-in-windows-forms
- https://learn.microsoft.com/dotnet/desktop/winforms/controls/custom-painting-drawing