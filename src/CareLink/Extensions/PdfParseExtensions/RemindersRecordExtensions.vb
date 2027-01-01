' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Runtime.CompilerServices

Public Module RemindersRecordExtensions

    <Extension>
    Public Sub InitializeFromStringTable(this As RemindersRecord, sTable As StringTable)
        If sTable Is Nothing Then Return
        this.LowReservoirWarning =
            sTable.GetSingleLineValue(Of String)(key:="Low Reservoir Warning ")
        this.Amount =
            sTable.GetSingleLineValue(Of String)(key:="Amount ")
        this.BolusBgCheck =
            sTable.GetSingleLineValue(Of String)(key:="Bolus BG Check ")
        Dim timeLeftStr As String =
            sTable.GetSingleLineValue(Of String)(key:="Set Change ")
        Dim onOff As String = "On"
        Dim duration As TimeSpan = TimeSpan.Zero
        If timeLeftStr.Equals(value:="Off", ComparisonType) Then
            onOff = "Off"
        Else
            duration = ParsePdfDuration(value:=timeLeftStr)
        End If
        this.SetChange = New AlertRecord(onOff, duration)
    End Sub

End Module
