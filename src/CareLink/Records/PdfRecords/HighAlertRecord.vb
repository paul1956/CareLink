' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Public Class HighAlertRecord

    Public Sub New(row As StringTable.Row, valueUnits As String)
        Me.InitializeFromRow(row, valueUnits)
    End Sub

    Public Sub New()
    End Sub

    Public Property [End] As String
    Public Property AlertBeforeHigh As String = "False"
    Public Property AlertOnHigh As String = "False"
    Public Property HighLimit As String
    Public Property IsValid As Boolean = False
    Public Property Name As String = ""
    Public Property MaxVolumeAtNight As String = ""
    Public Property RaiseLimit As String
    Public Property RiseAlert As String
    Public Property SnoozeTime As String
    Public Property SnoozeOn As String = "Off"
    Public Property Start As String
    Public Property TimeBeforeHigh As String = "15 Min"
    Public Property ValueUnits As String
End Class
