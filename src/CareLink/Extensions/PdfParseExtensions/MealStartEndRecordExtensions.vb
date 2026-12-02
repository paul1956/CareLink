' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Runtime.CompilerServices

Public Module MealStartEndRecordExtensions

    <Extension>
    Public Sub InitializeFromRow(this As MealStartEndRecord, row As StringTable.Row, key As String)
        ArgumentNullException.ThrowIfNull(argument:=row)
        If row.Columns.Count < 2 OrElse Not row.Columns(index:=0).StartsWith(value:=key, ComparisonType) Then
            Throw New InvalidDataException(message:=$"The missed-meal reminder row for {key} is invalid.")
        End If
        this.Start = row.Columns(index:=0).Substring(startIndex:=key.Length).Trim()
        this.End = row.Columns(index:=1).Trim()
        If String.IsNullOrWhiteSpace(value:=this.Start) OrElse String.IsNullOrWhiteSpace(value:=this.End) Then
            Throw New InvalidDataException(message:=$"The missed-meal reminder row for {key} has missing times.")
        End If
    End Sub

End Module
