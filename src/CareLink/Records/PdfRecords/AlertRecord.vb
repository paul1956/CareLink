' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Text.Json.Serialization
Imports CareLink.PdfTimeSerialization

Public Class AlertRecord

    Public Sub New(onOff As String, duration As TimeSpan)
        Me.OnOff = onOff
        Me.Duration = duration
    End Sub

    Public Property OnOff As String

    <JsonConverter(GetType(PdfDurationJsonConverter))>
    Public Property Duration As TimeSpan

    ''' <summary>
    '''  Gets or sets whether <see cref="Duration"/> is a strict upper bound.
    ''' </summary>
    Public Property IsLessThan As Boolean

End Class
