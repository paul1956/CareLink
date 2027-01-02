' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Text.Json.Serialization
Imports CareLink.PdfTimeSerialization

Public Class AutoSuspendRecord

    Public Sub New()
    End Sub

    Public Sub New(sTable As StringTable)
        Me.InitializeFromStringTable(sTable)

    End Sub

    Public Property Alarm As String = "Unknown"

    <JsonConverter(GetType(PdfDurationJsonConverter))>
    Public Property Time As New TimeSpan

End Class
