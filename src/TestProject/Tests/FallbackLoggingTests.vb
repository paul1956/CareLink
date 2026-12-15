' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports CareLink
Imports FluentAssertions
Imports Xunit

Public Class FallbackLoggingTests

    <Theory>
    <InlineData(LogLevel.InfoLevel, False)>
    <InlineData(LogLevel.VerboseLevel, False)>
    <InlineData(LogLevel.WarningLevel, True)>
    <InlineData(LogLevel.ErrorLevel, True)>
    Public Sub WriteFallbackLog_OnlyPersistsWarningsAndErrors(level As LogLevel, shouldWrite As Boolean)
        Dim directoryPath As String = Path.Combine(Path.GetTempPath(), $"CareLink-logs-{Guid.NewGuid():N}")

        Try
            WriteFallbackLog(message:="Test message", level, logFolder:=directoryPath)

            If shouldWrite Then
                Dim files As String() = Directory.GetFiles(path:=directoryPath, searchPattern:="CareLink_Log_*.log")
                files.Should().ContainSingle()
                File.ReadAllText(path:=files(0)).Should().Contain(expected:="Test message")
            Else
                Directory.Exists(path:=directoryPath).Should().BeFalse()
            End If
        Finally
            If Directory.Exists(path:=directoryPath) Then
                For Each filePath As String In Directory.GetFiles(path:=directoryPath)
                    File.Delete(path:=filePath)
                Next
                Directory.Delete(path:=directoryPath)
            End If
        End Try
    End Sub

End Class
