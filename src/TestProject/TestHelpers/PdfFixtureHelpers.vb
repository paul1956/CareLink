' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports Xunit

Friend Module PdfFixtureHelpers

    Friend Function GetPdfFixtureRows(directoryPath As String, searchPattern As String) As IEnumerable(Of Object())
        Dim files As String() = If(Directory.Exists(path:=directoryPath),
                                   Directory.GetFiles(path:=directoryPath, searchPattern),
                                   Array.Empty(Of String)())
        Array.Sort(array:=files)
        If files.Length = 0 Then
            Return {New Object() {Nothing}}
        End If

        Dim selector As Func(Of String, Object()) =
            Function(file As String)
                Return New Object() {file}
            End Function
        Return files.Select(selector)
    End Function

    Friend Sub RequirePdfFixture(filePath As String)
        Assert.SkipWhen(condition:=String.IsNullOrEmpty(value:=filePath) OrElse Not File.Exists(path:=filePath),
                        reason:=$"PDF fixture is unavailable: {If(filePath, "no matching files")}")
    End Sub

End Module
