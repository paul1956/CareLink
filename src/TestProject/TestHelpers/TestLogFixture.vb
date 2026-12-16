' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports CareLink
Imports Xunit

<Assembly: AssemblyFixture(GetType(TestLogFixture))>

Public Class TestLogFixture
    Implements IDisposable

    Private ReadOnly _gate As New Object()
    Private ReadOnly _messages As New List(Of String)()
    Private _closed As Boolean

    Public Sub New()
        Me.DirectoryPath = Path.Combine(Path.GetTempPath(), $"CareLink-test-logs-{Guid.NewGuid():N}")
        ConfigureFallbackLogDestination(logFolder:=Me.DirectoryPath,
                                        writer:=AddressOf Me.WriteLog)
    End Sub

    Public ReadOnly Property DirectoryPath As String

    Private Sub WriteLog(message As String, level As LogLevel)
        If level <> LogLevel.ErrorLevel AndAlso level <> LogLevel.WarningLevel Then
            Return
        End If
        SyncLock _gate
            If _closed Then
                Trace.TraceWarning(message:="A test attempted to log after test teardown.")
                Return
            End If
            _messages.Add(item:=message)
        End SyncLock
    End Sub

    Public Sub Dispose() Implements IDisposable.Dispose
        SyncLock _gate
            _closed = True
            _messages.Clear()
            GC.SuppressFinalize(obj:=Me)
        End SyncLock
    End Sub

    Public Function ReadLogs() As String()
        SyncLock _gate
            Return _messages.ToArray()
        End SyncLock
    End Function

End Class
