' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Runtime.CompilerServices

Public Module AutoSuspendRecordExtensions

    <Extension>
    Public Sub InitializeFromStringTable(this As AutoSuspendRecord, sTable As StringTable)
        If sTable Is Nothing Then
            Return
        End If
        this.Alarm = sTable.GetSingleLineValue(Of String)(key:="Auto Suspend ")
        If Not this.Alarm.Equals(value:="Off", ComparisonType) Then
            Dim duration As String = sTable.GetSingleLineValue(Of String)(key:="Time ")
            this.Time = ParsePdfDuration(value:=duration)
        End If
    End Sub

End Module
