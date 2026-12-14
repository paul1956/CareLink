---
name: vbnet-best-practices
description: Language semantics, compatibility, correctness, and code review for Visual Basic .NET.
---

# Visual Basic .NET best practices

## Establish project constraints

- Inspect the actual `.vbproj`, solution and applicable `Directory.Build.props` or targets. Determine target frameworks, language version, project style, output type, compiler options and existing conventions before choosing APIs or syntax.
- Preserve supported target frameworks, including .NET Framework 4.x, unless migration is explicitly requested. SDK-style project format alone does not imply a modern runtime.
- Respect the project's root namespace, default imports, conditional compilation and platform targets. Do not duplicate the root namespace in source declarations unintentionally.
- Use Visual Basic syntax and idioms rather than translating C# mechanically. Verify API availability for every target in a multi-targeted project.
- Use named arguments when the argument expression differs from the parameter name. If the argument is a simple variable with the same name as the parameter, ignoring case, do not add or suggest a redundant name:= prefix. Name Boolean literals as required by the existing Boolean rule. Preserve valid VB argument ordering and syntax.

## Type safety and semantics

- Prefer `Option Strict On` and `Option Explicit On` for new projects. Respect the project's `Option Infer` policy and use explicit types when inference is disabled or clarity requires them. Do not change project-wide compiler options casually.
- Prefer generics and strongly typed APIs over late binding and `Object`. Use `DirectCast` for compatible reference or unboxing conversions, `TryCast` for optional reference casts, and `CType` or appropriate conversion functions for other conversions. `TryCast` is not a general numeric conversion.
- Use `Is Nothing` and `IsNot Nothing` for reference identity checks. Remember `Nothing` assigned to a non-nullable value type represents its default value, not a null reference. Use `Nullable(Of T)` where absence is meaningful.
- Use `AndAlso` and `OrElse` when short-circuit evaluation is needed. Use the `If` operator instead of `IIf` to avoid evaluating both branches unnecessarily.
- Use ByRef only when a procedure must modify the caller’s variable; ByVal is the default in VB procedure definitions and should normally be omitted. ByVal on a reference type does not make the referenced object immutable.
- There are Public Shortcuts for common common Text Comparison Constants found in Module TextComparisonConstants use them where possible to avoid magic numbers and improve readability. When used do not repeat the constant value in the code, use the constant name instead. For example, for string comparisons. use `StringComparer.OrdinalIgnoreCase` as in
   `If normalized.StartsWith(value:=rootPrefix, ComparisonType) Then
        relativeName = normalized.Substring(startIndex:=rootPrefix.Length)
    End If`
- Account for VB-specific behavior: `For ... Next` bounds are inclusive; array declarations specify the upper bound rather than the length; `\` performs integer division; numeric conversions such as `CInt` may round rather than truncate.
- Use explicit string comparison semantics (`StringComparison.Ordinal` or `OrdinalIgnoreCase` for identifiers where appropriate), rather than relying on ambient culture or `Option Compare`.
- Prefer `NameOf` over hard-coded member names. Avoid ambiguous overloads, implicit narrowing, and unintended default-property access through explicit casts or overload selection.

## Reliability, ownership and performance

- Validate public inputs and preserve documented exception types and contracts. Catch only exceptions that can be handled meaningfully; use `Throw` to rethrow while preserving the original stack trace.
- Use `Using` for owned `IDisposable` resources. Do not dispose borrowed resources. Unsubscribe long-lived event subscriptions when the subscriber is disposed.
- Use `Using`/`Try ... Finally` for deterministic cleanup, including exceptional paths. Avoid finalizers unless unmanaged ownership genuinely requires them; prefer `SafeHandle` for native handles where applicable.
- Use `StringBuilder`, collections and algorithms appropriate to the workload. Avoid repeated enumeration of deferred sequences and unnecessary allocations in measured hot paths. Do not assume that LINQ or imperative loops are always superior.
- Keep shared mutable state synchronized. Do not use a public object, a string, or `Me` as a general lock target; choose a private lock object when appropriate.
- Preserve designer-managed files, generated code and existing public API compatibility. Make focused changes instead of unrelated formatting or architecture rewrites.

## Compatibility and verification

- Verify APIs against target frameworks; for example, `ArgumentNullException.ThrowIfNull`, `Task.WaitAsync` and `Control.InvokeAsync` are not universally available in classic .NET Framework.
- Build with the project's established toolchain: Visual Studio/MSBuild may be required for classic project formats or Windows desktop workloads. Use the repository's existing test framework and CI conventions.
- Test error paths, boundary values, nullability contracts, overflow, culture-sensitive inputs and resource cleanup where relevant. Report unavailable validation explicitly.

## References

- https://learn.microsoft.com/dotnet/visual-basic/
- https://learn.microsoft.com/dotnet/visual-basic/language-reference/statements/option-strict-statement
- https://learn.microsoft.com/dotnet/standard/frameworks