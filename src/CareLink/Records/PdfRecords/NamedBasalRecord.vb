' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Public Class NamedBasalRecord

    Public Sub New()
    End Sub

    Public Property Active As Boolean = False
    Public Property BasalRates As New List(Of BasalRateRecord)
    Public Property Total24Hour As String = EmptyString
    Public Property IsValid As Boolean = False

    Public Sub UpdateBasalRates(sTable As StringTable)
        For Each e As IndexClass(Of StringTable.Row) In sTable.Rows.WithIndex
            If e.IsFirst Then
                Continue For
            End If
            Dim value As String = e.Value.Columns(index:=0)
            Dim item As New BasalRateRecord()
            item.InitializeFromString(value)
            If Not item.IsValid Then Exit For
            Me.BasalRates.Add(item)
            Me.IsValid = True
        Next
    End Sub

End Class
