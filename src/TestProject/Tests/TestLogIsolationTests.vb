' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports CareLink
Imports FluentAssertions
Imports Xunit

<Collection("Sequential")>
Public Class TestLogIsolationTests

    Private ReadOnly _logs As TestLogFixture

    Public Sub New(logs As TestLogFixture)
        _logs = logs
    End Sub

    <Fact>
    Public Sub ApplicationLogMessage_IsCapturedWithoutCreatingLogFiles()
        Dim message As String = $"Test log {Guid.NewGuid():N}"

        LogMessage(message, level:=LogLevel.ErrorLevel)

        s_fallbackLogFolder.Should().Be(expected:=_logs.DirectoryPath)
        Directory.Exists(path:=_logs.DirectoryPath).Should().BeFalse()
        Dim predicate As Func(Of String, Boolean) =
            Function(contents As String)
                Return contents.Contains(value:=message, ComparisonType)
            End Function
        _logs.ReadLogs().Any(predicate).Should().BeTrue()
    End Sub

    <Fact>
    Public Sub InvalidPdfWarning_IsCapturedWithoutCreatingLogFiles()
        Dim filePath As String = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.pdf")
        Dim record As New PdfSettingsRecord(pdfFilePath:=filePath)

        record.IsValid.Should().BeFalse()
        Directory.Exists(path:=_logs.DirectoryPath).Should().BeFalse()
        Dim predicate As Func(Of String, Boolean) =
            Function(contents As String)
                Return contents.Contains(value:="Device settings PDF rejected (FileNotFoundException).",
                                         ComparisonType)
            End Function
        _logs.ReadLogs().Any(predicate).Should().BeTrue()
    End Sub

End Class
