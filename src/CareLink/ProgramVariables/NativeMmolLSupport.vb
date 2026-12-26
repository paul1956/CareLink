' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Public Module NativeMmolLSupport

    ''' <summary>
    '''  Gets the string representation of the current blood glucose units.
    ''' </summary>
    ''' <returns>
    '''  "Mmol/l" if <see cref="NativeMmolL"/> is <see langword="True"/>;
    '''  otherwise returns "mg/dL".
    ''' </returns>
    Public ReadOnly Property BgUnits As String
        Get
            Return If(NativeMmolL,
                      "Mmol/l",
                      "mg/dL")
        End Get
    End Property

    ''' <summary>
    '''  Gets whether the current patient's blood glucose units are mmol/L.
    ''' </summary>
    ''' <exception cref="InvalidOperationException">
    '''  Patient data or recognized glucose units are unavailable.
    ''' </exception>
    Public ReadOnly Property NativeMmolL As Boolean
        Get
            Dim patient As PatientDataInfo = PatientData
            If patient Is Nothing Then
                Throw New InvalidOperationException(message:="Patient data is unavailable; glucose units are unknown.")
            End If
            Dim units As Boolean? = patient.NativeMmolL
            If Not units.HasValue Then
                Dim message As String =
                    $"Unrecognized or missing blood glucose units: '{patient.BgUnits}'."
                Throw New InvalidOperationException(message)
            End If
            Return units.Value
        End Get
    End Property

    ''' <summary>
    '''  Gets the current SG target value.
    ''' </summary>
    ''' <returns>
    '''  The current SG target value.
    ''' </returns>
    Friend Function GetSgTarget() As Single
        Return If(CurrentUser.CurrentTarget <> 0,
                  CurrentUser.CurrentTarget,
                  If(NativeMmolL,
                     MmolLItemsPeriod.Last.Value,
                     MgDlItems.Last.Value))
    End Function

    ''' <summary>
    '''  Gets the maximum Y value for plotting, based on <see cref="NativeMmolL"/> setting.
    ''' </summary>
    ''' <returns>
    '''  The maximum Y value for plotting.
    ''' </returns>
    Friend Function GetYMaxNativeMmolL() As Single
        Return If(NativeMmolL,
                  MmolL22Max,
                  MmDl400Max)
    End Function

    ''' <summary>
    '''  Gets the minimum Y value for plotting, based on <see cref="NativeMmolL"/> setting.
    ''' </summary>
    ''' <returns>
    '''  The minimum Y value for plotting in the selected units.
    ''' </returns>
    Friend Function GetYMinNativeMmolL() As Single
        Return If(NativeMmolL,
                  MmolL2_8Min,
                  MmDl50Min)
    End Function

    ''' <summary>
    '''  Gets the standard format string for chart axis values
    '''  based on the current mmol/L setting.
    ''' </summary>
    ''' <returns>
    '''  The standard format string for chart axis values.
    ''' </returns>
    Public Function GetChartAxisFormat(nativeMmolL As Boolean) As String
        Return If(nativeMmolL,
                  "0.0",
                  "0")
    End Function

    ''' <summary>
    '''  Gets the number of Precision Digits for String conversion based
    '''  on the current mmol/L setting.
    ''' </summary>
    ''' <returns>if MmolL 2 or 0 if mg/dL </returns>
    Public Function GetPrecisionDigits() As Integer
        Return If(NativeMmolL, 2, 0)
    End Function

    ''' <summary>
    '''  Gets the standard format string for blood glucose values
    '''  based on the current mmol/L setting.
    ''' </summary>
    ''' <param name="withSign">
    '''  If <see langword="True"/>, includes a sign (+ or -) in the format;
    '''  if <see langword="False"/>, no sign is included;
    '''  if <see langword="Nothing"/>, uses "F1" for mmol/L and "F0" for mg/dL.
    ''' </param>
    ''' <returns>
    '''  The standard format string for blood glucose values.
    ''' </returns>
    Public Function GetSgFormat(nativeMmolL As Boolean,
                                Optional withSign As Boolean? = Nothing) As String
        If nativeMmolL Then
            ' One required decimal place
            If withSign Is Nothing Then
                Return "0.0"
            ElseIf withSign.Value Then
                Return "+0.0;-0.0;0.0"
            Else
                Return "0.0"
            End If
        Else
            ' Rounded whole number
            If withSign Is Nothing Then
                Return "0"
            ElseIf withSign.Value Then
                Return "+0;-0;0"
            Else
                Return "0"
            End If
        End If
    End Function

    ''' <summary>
    '''   Maps a unit key to its string representation.
    ''' </summary>
    ''' <param name="key">The unit key to map.</param>
    ''' <returns>The string representation of the unit key.</returns>
    Public Function MapUnitString(key As String) As String
        Dim value As String = Nothing
        If UnitsStrings.TryGetValue(key, value) Then
            Return value
        Else
            ' Key becomes headerText if its unknown
            Return key
        End If
    End Function

End Module
