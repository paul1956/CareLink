' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports CareLink
Imports Xunit

Public Class InitializationOrderTests

    <Fact>
    Public Sub CountryRegions_ContainOnlyCodedCountriesAndClinical()
        Assert.Equal(expected:="United States",
                     actual:=s_countryNameToRegionList(key:="United States"))
        Assert.Equal(expected:="Clinical",
                     actual:=s_countryNameToRegionList(key:="Clinical"))
        For Each country As String In s_countryNameToRegionList.Keys
            Dim condition As Boolean =
                Comparer.Equals(x:=country, y:="Clinical") OrElse s_countryToCodeList.ContainsKey(key:=country)
            Assert.True(condition,
                        userMessage:=$"No country code for {country}.")
        Next
    End Sub

    <Fact>
    Public Sub TimeConstants_AreInitializedFromTheirSourceValues()
        Assert.Equal(expected:=300,
                     actual:=FiveMinutesInSeconds)
        Assert.Equal(expected:=60000,
                     actual:=RefreshRate1Min)
        Assert.Equal(expected:=30000,
                     actual:=ThirtySecondsInMilliseconds)
        Assert.Equal(expected:=Eleven59.ToHoursMinutes(),
                     actual:=Eleven59PM)
        Assert.Equal(expected:=Midnight.ToHoursMinutes(),
                     actual:=MidnightStr)
    End Sub

End Class
