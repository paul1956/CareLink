' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports CareLink
Imports Xunit

Public Class MealStartEndRecordTests

    <Theory>
    <InlineData("Meal 1 Off", "Off", "Off", "Off")>
    <InlineData("Meal 1 08:00", "10:00", "08:00", "10:00")>
    Public Sub ParsesSeparateStartAndEndCells(first As String,
                                              second As String,
                                              start As String,
                                              finish As String)
        Dim row As New StringTable.Row(columns:=New List(Of String) From {first, second})

        Dim record As New MealStartEndRecord(r:=row, key:="Meal 1")

        Assert.Equal(expected:=start,
                     actual:=record.Start)
        Assert.Equal(expected:=finish,
                     actual:=record.End)
    End Sub

    <Fact>
    Public Sub RejectsMissingEndCell()
        Dim row As New StringTable.Row(columns:=New List(Of String) From {"Meal 1 08:00"})
        Dim testCode As Action =
            Sub()
                Dim record As New MealStartEndRecord(r:=row, key:="Meal 1")
            End Sub

        Assert.Throws(Of InvalidDataException)(testCode)
    End Sub

End Class
