' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Friend Structure DayNightInfo
    Public IsDay As Boolean
    Public Position As Date
    Public Value As Single

    Public Sub New(position As Date, value As Single, isDay As Boolean)
        Me.Position = position
        Me.Value = value
        Me.IsDay = isDay
    End Sub

    Public Overrides Function Equals(obj As Object) As Boolean
        If Not (TypeOf obj Is DayNightInfo) Then
            Return False
        End If

        Dim other As DayNightInfo = DirectCast(obj, DayNightInfo)
        Return Position = other.Position AndAlso
               Value = other.Value AndAlso
               IsDay = other.IsDay
    End Function

    Public Overrides Function GetHashCode() As Integer
        Return HashCode.Combine(Position, Value, IsDay)
    End Function

End Structure
