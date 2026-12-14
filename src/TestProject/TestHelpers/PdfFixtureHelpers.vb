' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Runtime.CompilerServices
Imports CareLink
Imports Xunit

Friend Module PdfFixtureHelpers

    Private Function GetPdfFixtureDirectories(callerFilePath As String) As String()
        Dim testDataPath As String = GetTestDataPath(path:=callerFilePath)
        If String.IsNullOrEmpty(value:=testDataPath) Then
            Return Array.Empty(Of String)()
        End If

        Dim projectDirectory As DirectoryInfo = Directory.GetParent(path:=testDataPath)
        Return If(projectDirectory Is Nothing,
                  Array.Empty(Of String)(),
                  {Path.Combine(projectDirectory.FullName, "AnonymizedPdfTestData"),
                   Path.Combine(projectDirectory.FullName, "LocalTestData")})
    End Function

    Private Function GetPdfFixtureRowsFromDirectories(directoryPaths As IEnumerable(Of String),
                                                      searchPattern As String) As IEnumerable(Of Object())
        Dim predicate As Func(Of String, Boolean) =
            Function(fixtureDirectory As String)
                Return Directory.Exists(path:=fixtureDirectory)
            End Function

        Dim existingDirectories As IEnumerable(Of String) =
            directoryPaths.Where(predicate)
        Dim selector As Func(Of String, IEnumerable(Of String)) =
            Function(fixtureDirectory As String)
                Return Directory.GetFiles(path:=fixtureDirectory, searchPattern)
            End Function

        Dim files As String() =
            existingDirectories.SelectMany(selector).
                                Distinct(Comparer).
                                ToArray()
        Array.Sort(array:=files)
        If files.Length = 0 Then
            Return {New Object() {Nothing}}
        End If

        Dim selector2 As Func(Of String, Object()) =
            Function(file As String)
                Return New Object() {file}
            End Function
        Return files.Select(selector:=selector2)
    End Function

    Friend Function GetPdfFixturePath(
        fileName As String,
        <CallerFilePath> Optional callerFilePath As String = "") As String

        Dim directories As String() = GetPdfFixtureDirectories(callerFilePath)
        For Each directoryPath As String In directories
            Dim candidate As String =
                Path.Combine(directoryPath, fileName)

            If File.Exists(path:=candidate) Then
                Return candidate
            End If
        Next

        Return If(directories.Length = 0,
                  String.Empty,
                  Path.Combine(directories(0), fileName))
    End Function

    Friend Function GetPdfFixtureRows(directoryPath As String,
                                      searchPattern As String) As IEnumerable(Of Object())

        Return GetPdfFixtureRowsFromDirectories(directoryPaths:=New String() {directoryPath},
                                                searchPattern)
    End Function

    Friend Function GetPdfFixtureRowsFromFixtureDirectories(
        searchPattern As String,
        <CallerFilePath> Optional callerFilePath As String = "") As IEnumerable(Of Object())
        Return GetPdfFixtureRowsFromDirectories(directoryPaths:=GetPdfFixtureDirectories(callerFilePath),
                                                searchPattern)
    End Function

    Friend Sub RequirePdfFixture(filePath As String)
        Assert.SkipWhen(condition:=String.IsNullOrEmpty(value:=filePath) OrElse Not File.Exists(path:=filePath),
                        reason:=$"PDF fixture is unavailable: {If(filePath, "no matching files")}")
    End Sub

End Module
