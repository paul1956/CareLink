' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Text.Json.Serialization
Imports CareLink.PdfTimeSerialization

Public Class InsulinSensitivityRecord

    <JsonConverter(GetType(PdfTimeOnlyJsonConverter))>
    Public Property [Time] As TimeOnly

    Public Property IsValid As Boolean = False
    Public Property Sensitivity As Single

End Class
