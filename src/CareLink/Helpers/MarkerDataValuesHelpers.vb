' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Runtime.CompilerServices

Friend Module MarkerDataValuesHelpers

    ''' <summary>
    '''  Gets the activation type from the specified marker.
    ''' </summary>
    ''' <param name="item">
    '''  The marker to get the activation type from.
    ''' </param>
    ''' <returns>The activation type as a string.</returns>
    <Extension>
    Friend Function GetActivationType(item As Marker) As String
        Return item.Data.DataValues.ActivationType
    End Function

    ''' <summary>
    '''  Gets the amount from the specified marker.
    ''' </summary>
    ''' <param name="item">The marker to get the amount from.</param>
    ''' <returns>The amount as an integer.</returns>
    <Extension>
    Friend Function GetAmount(item As Marker) As Integer
        Return CInt(Math.Round(a:=item.Data.DataValues.Amount))
    End Function

    ''' <summary>
    '''  Gets the blood glucose units from the specified marker.
    ''' </summary>
    ''' <param name="item">The marker to get the blood glucose units from.</param>
    ''' <returns>The blood glucose units as a string.</returns>
    <Extension>
    Friend Function GetBgUnits(item As Marker) As String
        Return item.Data.DataValues.BgUnits
    End Function

    ''' <summary>
    '''  Gets the bolus amount from the specified marker.
    ''' </summary>
    ''' <param name="item">The marker to get the bolus amount from.</param>
    ''' <returns>The bolus amount.</returns>
    <Extension>
    Friend Function GetBolusAmount(item As Marker) As Single
        Return item.Data.DataValues.BolusAmount.RoundToStep()
    End Function

    ''' <summary>
    ''' Gets the calibration success status from the specified marker.
    ''' </summary>
    ''' <param name="item">
    '''  The marker to get the calibration success status from.
    ''' </param>
    ''' <returns>
    '''  A string indicating whether calibration was accepted or not.
    ''' </returns>
    <Extension>
    Friend Function GetCalibrationAcceptedStatus(item As Marker) As String
        Return If(item.GetCalibrationSuccess,
                  "accepted",
                  "not accepted")
    End Function

    <Extension>
    Friend Function GetCalibrationSuccess(item As Marker) As Boolean
        Return item.Data.DataValues.CalibrationSuccess
    End Function

    ''' <summary>
    '''  Gets the rounded delivered fast amount from the specified marker.
    ''' </summary>
    ''' <param name="item">
    '''  The marker to get the delivered fast amount from.
    ''' </param>
    ''' <returns>
    '''  The delivered fast amount rounded to the nearest step.
    ''' </returns>
    <Extension>
    Friend Function GetDeliveredFastAmount(item As Marker) As Single
        Return item.Data.DataValues.DeliveredFastAmount.RoundToStep()
    End Function

    ''' <summary>
    '''  Gets the delivery suspended status from the specified marker.
    ''' </summary>
    ''' <param name="item">
    '''  The marker to get the delivery suspended status from.
    ''' </param>
    ''' <returns>True if delivery is suspended; otherwise, false.</returns>
    <Extension>
    Friend Function GetDeliverySuspended(item As Marker) As Boolean
        Return item.Data.DataValues.DeliverySuspended
    End Function

    ''' <summary>
    '''  Gets Notes from the specified marker.
    ''' </summary>
    ''' <param name="item">The marker to get the notes from.</param>
    ''' <returns>Notes about the current marker.</returns>
    <Extension>
    Friend Function GetNotes(item As Marker) As String
        Return item.Data.DataValues.Notes
    End Function

    ''' <summary>
    '''  Gets the unit value from the specified marker.
    ''' </summary>
    ''' <param name="item">The marker to get the unit value from.</param>
    ''' <returns>The unit value.</returns>
    <Extension>
    Friend Function GetUnitValue(item As Marker) As Single
        Return If(Single.IsNaN(f:=item.Data.DataValues.UnitValue) OrElse
           Single.IsInfinity(f:=item.Data.DataValues.UnitValue),
            Single.NaN,
            item.Data.DataValues.UnitValue)
    End Function

    ''' <summary>
    '''  Gets the rounded unit value from the specified marker.
    ''' </summary>
    ''' <param name="item">The marker to get the rounded unit value from.</param>
    ''' <returns>The rounded unit value.</returns>
    <Extension>
    Friend Function GetUnitValueRounded(item As Marker) As Single
        Dim f As Single = item.GetUnitValue()
        Return If(Single.IsNaN(f),
                  Single.NaN,
                  f.RoundSg())
    End Function

End Module
