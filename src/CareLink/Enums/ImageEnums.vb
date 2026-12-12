' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.ComponentModel

Public Module ImageEnums

    Public Enum ImageEnum

        <Description("AboutBox")>
        AboutBox

        <Description("AboutBoxDark")>
        AboutBoxDark

        <Description("AdvancedView")>
        AdvancedView

        <Description("AdvancedViewDark")>
        AdvancedViewDark

        <Description("CalibrationDot")>
        CalibrationDot

        <Description("CalibrationDotRed")>
        CalibrationDotRed

        <Description("ongraph_status_bg")>
        CalibrationDotRedSmall

        <Description("grey_blood_glucose_icon")>
        CalibrationDotSmall

        <Description("CalibrationNotReady")>
        CalibrationNotReady

        <Description("CalibrationUnavailable")>
        CalibrationUnavailable

        <Description("Copy")>
        Copy

        <Description("CopyDark")>
        CopyDark

        <Description("Exit")>
        [Exit]

        <Description("ExitDark")>
        ExitDark

        <Description("ExitFullScreen")>
        ExitFullScreen

        <Description("ExitFullScreenDark")>
        ExitFullScreenDark

        <Description("ExportData")>
        ExportData

        <Description("FeedbackSmile_16x")>
        FeedbackSmile_16x

        <Description("FeedbackSmile_16xDark")>
        FeedbackSmile_16xDark

        <Description("FlexActiveInsulinReset")>
        FlexActiveInsulinReset

        <Description("FlexPump")>
        FlexPump

        <Description("GridLight")>
        GridLight

        <Description("InfusionLifeExpired")>
        InfusionLifeExpired

        <Description("InfusionLifeMaster")>
        InfusionLifeMaster

        <Description("InfusionLifeUnknown")>
        InfusionLifeUnknown

        <Description("InfusionNotsetup")>
        InfusionNotsetup

        <Description("simplera_rapid_icon-graph@2x")>
        InsulinVial

        <Description("simplera_rapid_icon-graph")>
        InsulinVialTiny

        <Description("LoginDark")>
        LoginDark

        <Description("LoginLight")>
        LoginLight

        <Description("ongraph_status_snack")>
        MealImage

        <Description("ongraph_status_snack@3x")>
        MealImageLarge

        <Description("icon_event_other_2")>
        NoteImage

        <Description("NotificationAlert_16x")>
        NotificationAlert_16x

        <Description("NotificationAlertGray_16x")>
        NotificationAlertGray_16x

        <Description("NotificationAlertRed_16x")>
        NotificationAlertRed_16x

        <Description("OpenFile")>
        OpenFile

        <Description("OpenFileDark")>
        OpenFileDark

        <Description("OpenProjectFolder")>
        OpenProjectFolder

        <Description("OpenProjectFolderDark")>
        OpenProjectFolderDark

        <Description("PumpBattery780GCritical")>
        PumpBattery780GCritical

        <Description("PumpBattery780GFull")>
        PumpBattery780GFull

        <Description("PumpBattery780GHigh")>
        PumpBattery780GHigh

        <Description("PumpBattery780GLow")>
        PumpBattery780GLow

        <Description("PumpBattery780GMedium")>
        PumpBattery780GMedium

        <Description("PumpBattery780GUnknown")>
        PumpBattery780GUnknown

        <Description("PumpBatteryFlexMaster")>
        PumpBatteryFlexMaster

        <Description("PumpBatteryFlexUnknown")>
        PumpBatteryFlexUnknown

        <Description("PumpConnectivityToInstinctOK")>
        PumpConnectivityToInstinctOK

        <Description("PumpConnectivityToPhoneNotOK")>
        PumpConnectivityToPhoneNotOK

        <Description("PumpConnectivityToPhoneOK")>
        PumpConnectivityToPhoneOK

        <Description("PumpConnectivityToSimpleraOK")>
        PumpConnectivityToSimpleraOK

        <Description("PumpConnectivityToTransmitterNotOK")>
        PumpConnectivityToTransmitterNotOK

        <Description("PumpConnectivityToTransmitterOK")>
        PumpConnectivityToTransmitterOK

        <Description("PumpConnectivityToTransmitterUnknown")>
        PumpConnectivityToTransmitterUnknown

        <Description("QuestionMark")>
        QuestionMark

        <Description("ReservoirEmpty")>
        ReservoirEmpty

        <Description("ReservoirRemainsOver01Percent")>
        ReservoirRemainsOver01Percent

        <Description("ReservoirRemainsOver15Percent")>
        ReservoirRemainsOver15Percent

        <Description("ReservoirRemainsOver29Percent")>
        ReservoirRemainsOver29Percent

        <Description("ReservoirRemainsOver43Percent")>
        ReservoirRemainsOver43Percent

        <Description("ReservoirRemainsOver57Percent")>
        ReservoirRemainsOver57Percent

        <Description("ReservoirRemainsOver71Percent")>
        ReservoirRemainsOver71Percent

        <Description("ReservoirRemainsOver85Percent")>
        ReservoirRemainsOver85Percent

        <Description("ReservoirRemainsUnknown")>
        ReservoirRemainsUnknown

        <Description("SelectAll")>
        SelectAll

        <Description("SelectAllDark")>
        SelectAllDark

        <Description("SensorCommunicationLost")>
        SensorCommunicationLost

        <Description("SensorExpirationUnknown")>
        SensorExpirationUnknown

        <Description("ic_calendar_expired@3x")>
        SensorExpired

        <Description("ic_calendar_alert@2x")>
        SensorExpiringSoon

        <Description("SensorLifeNotOK")>
        SensorLifeNotOK

        <Description("ic_calendar_normal@3x")>
        SensorLifeOK

        <Description("Shield")>
        Shield

        <Description("ShieldDisabled")>
        ShieldDisabled

        <Description("SmartGuardShield")>
        SmartGuardShield

        <Description("SmartGuardShieldDeliverySuspended")>
        SmartGuardShieldDeliverySuspended

        <Description("SmartGuardShieldExercise")>
        SmartGuardShieldExercise

        <Description("icon_time_changed")>
        TimeChanged

        <Description("TransmitterBatteryCritical")>
        TransmitterBatteryCritical

        <Description("TransmitterBatteryFull")>
        TransmitterBatteryFull

        <Description("TransmitterBatteryLow")>
        TransmitterBatteryLow

        <Description("TransmitterBatteryMedium")>
        TransmitterBatteryMedium

        <Description("TransmitterBatteryOK")>
        TransmitterBatteryOK

        <Description("TransmitterBatteryUnknown")>
        TransmitterBatteryUnknown

#Region "Not used programically only testing"

        <Description("iconimage")>
        iconimage

#End Region

        <Description("Sun")>
        Sun

        <Description("Moon")>
        Moon

    End Enum

End Module
