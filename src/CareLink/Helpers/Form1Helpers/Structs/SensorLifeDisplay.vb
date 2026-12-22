' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Friend Structure SensorLifeDisplay

    Friend Sub New(daysLeft As String, timeLeft As String, imageId As ImageEnum)
        Me.DaysLeft = daysLeft
        Me.TimeLeft = timeLeft
        Me.ImageId = imageId
    End Sub

    Friend ReadOnly Property DaysLeft As String
    Friend ReadOnly Property TimeLeft As String
    Friend ReadOnly Property ImageId As ImageEnum

End Structure
