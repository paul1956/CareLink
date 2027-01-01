' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Runtime.CompilerServices

Public Module HighAlertRecordExtensions

    <Extension>
    Public Sub InitializeFromRow(this As HighAlertRecord, row As StringTable.Row, valueUnits As String)
        ArgumentNullException.ThrowIfNull(argument:=row)
        If row.Columns.Count < 4 Then
            Throw New InvalidDataException(message:="A high-alert row must contain four columns.")
        End If
        Dim values As String() = row.Columns(index:=0).Split(separator:=" "c, Options)
        If values.Length <> 2 Then
            Throw New InvalidDataException(message:="A high-alert row must contain a start time and limit.")
        End If

        this.ValueUnits = valueUnits
        this.Start = values(0).ToTimeOnly()
        this.HighLimit = values(1)
        this.AlertOnHigh = (Not String.IsNullOrWhiteSpace(value:=row.Columns(index:=1))).ToString()
        this.AlertBeforeHigh = (Not String.IsNullOrWhiteSpace(value:=row.Columns(index:=2))).ToString()
        If this.AlertBeforeHigh = Boolean.TrueString Then
            this.TimeBeforeHigh = "15 Min *Verify!"
        End If
        this.RiseAlert = (Not String.IsNullOrWhiteSpace(value:=row.Columns(index:=3))).ToString()
        this.RaiseLimit = row.Columns(index:=3)
        this.IsValid = True
    End Sub

End Module
