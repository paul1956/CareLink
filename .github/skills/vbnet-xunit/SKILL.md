---
name: vbnet-xunit
description: Regression tests and xUnit practices for Visual Basic .NET.
---

# xUnit testing for Visual Basic .NET

## Establish the test environment

- Inspect the test project, target frameworks, package references and runner configuration. Distinguish xUnit v2 and v3; do not silently migrate the framework or add packages without a reason. Ensure the chosen version supports the actual target frameworks.
- Respect existing test conventions and use the repository's real build/test commands. Classic .NET Framework and Windows desktop tests may require a Windows runner, reference assemblies, and the appropriate MSBuild or test host.
- Use xUnit only when it is already used or requested; do not replace MSTest, NUnit or another established framework merely because this skill is installed.

## Write meaningful tests

- In this solution, FluentAssertions is already referenced by the test project.
  Use FluentAssertions for all new assertions; do not use xUnit `Assert.*` methods
  for assertions. Use xUnit attributes and data providers such as `<Fact>`,
  `<Theory>`, and `<InlineData(...)>` as appropriate.
- Prefer assertions that describe the expected behavior clearly, such as
  `actual.Should().Be(expected)`, collection assertions, and FluentAssertions
  exception assertions. Keep assertions focused on observable behavior.
- When applying this skill in another project, inspect its package references and
  existing test conventions. Use FluentAssertions when it is available and
  consistent with the project; do not add it as a dependency without a reason.

## Example

```vb
Imports System
Imports System.Threading.Tasks
Imports FluentAssertions
Imports Xunit

Public Class IdentifierTests

    <Theory>
    <InlineData("  ABC  ", "ABC")>
    <InlineData("", "")>
    Public Sub NormalizeIdentifier_TrimsWhitespace(value As String, expected As String)
        Identifier.NormalizeIdentifier(value).Should().Be(expected)
    End Sub

    <Fact>
    Public Sub NormalizeIdentifier_RejectsNothing()
        Dim act As Action = Sub() Identifier.NormalizeIdentifier(Nothing)

        act.Should().Throw(Of ArgumentNullException)().WithParameterName("value")
    End Sub

    <Fact>
    Public Async Function LoadAsync_RejectsInvalidInput() As Task
        Dim act As Func(Of Task) = Function() LoadAsync(Nothing)

        Await act.Should().ThrowAsync(Of ArgumentNullException)()
    End Function

End Class
```

The example uses placeholder APIs (`Identifier.NormalizeIdentifier` and
`LoadAsync`); replace them with methods from the project under test. It demonstrates
xUnit attributes with FluentAssertions assertions.

## Validation

Run focused tests and the full relevant suite. When fixing a bug, demonstrate that the regression test fails before the fix and passes afterwards when practical. Do not report successful tests that were not executed; verify that the runner discovered a nonzero number of tests. Report failures or unavailable platform/toolchain requirements.

## References

- https://xunit.net/
- https://learn.microsoft.com/dotnet/core/testing/unit-testing-best-practices