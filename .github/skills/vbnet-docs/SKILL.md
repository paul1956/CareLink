---
name: vbnet-docs
description: XML documentation and maintainable API comments for Visual Basic .NET.
---

# Visual Basic .NET documentation

- Follow the repository's language, tone and documentation conventions. Use VB XML documentation comments (`'''`) immediately above the declaration, including above attributes when present.
- Explain the contract and caller-visible behavior, not a restatement of the member name or implementation. Use concise complete sentences for `<summary>`. Add `<remarks>` for non-obvious constraints, thread safety, ownership, side effects, compatibility or performance characteristics.
- Use `<param name="...">` for actual parameters, `<typeparam name="...">` for generic type parameters, `<returns>` for function results, and `<value>` for property values where useful. Do not add `<returns>` to `Sub` methods.
- Use `<exception cref="...">` for meaningful exceptions callers are expected to handle; document the condition under which each can occur. Do not promise exceptions or behavior the implementation does not guarantee.
- Use `<paramref name="..."/>`, `<typeparamref name="..."/>`, `<see cref="..."/>`, `<seealso cref="..."/>` and `<c>` to link or format code identifiers. Ensure references resolve with the VB compiler and escape XML-sensitive characters (`&amp;`, `&lt;`, `&gt;`).
- Prefer `<inheritdoc/>` where supported by the documentation toolchain and where an inherited contract genuinely applies; otherwise write explicit documentation. Do not assume all XML consumers expand inherited comments.
- Document `Nothing`, empty inputs, returned collections, units, indexing, ownership and cancellation semantics where they matter. Keep comments synchronized with behavioral changes.
- Preserve existing public names and signatures. Do not modify implementation solely to satisfy a comment unless the requested task includes correcting behavior.

## Example

```vb
''' <summary>
'''  Returns the normalized identifier for the specified value.
''' </summary>
''' <param name="value">The identifier to normalize.</param>
''' <returns>The identifier with leading and trailing whitespace removed.</returns>
''' <exception cref="ArgumentNullException">
''' <paramref name="value"/> is <see langword="Nothing"/>.
''' </exception>
Public Shared Function NormalizeIdentifier(value As String) As String
    If value Is Nothing Then Throw New ArgumentNullException(NameOf(value))
    Return value.Trim()
End Function
```

## Verification

Build with XML documentation enabled when the project supports it. Fix invalid XML, unresolved references, parameter-name mismatches and inaccurate descriptions in the changed scope. Review generated documentation if the repository has a documentation build.

## References

- https://learn.microsoft.com/dotnet/visual-basic/programming-guide/program-structure/documenting-your-code-with-xml
- https://learn.microsoft.com/dotnet/visual-basic/language-reference/xmldoc/
- 