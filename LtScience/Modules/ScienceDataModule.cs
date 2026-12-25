/*
 * L-Tech Scientific Industries Continued
 * Copyright © 2015-2026, Arne Peirs (Olympic1)
 * Copyright © 2016-2026, Jonathan Bayer (linuxgurugamer)
 *
 * Kerbal Space Program is Copyright © 2011-2022 Squad. See https://kerbalspaceprogram.com/.
 * This project is in no way associated with nor endorsed by Squad.
 *
 * This file is part of Olympic1's L-Tech (Continued). Original author of L-Tech is 'ludsoe' on the KSP Forums.
 * This file was not part of the original L-Tech but was written by Arne Peirs.
 * Copyright © 2015-2026, Arne Peirs (Olympic1)
 *
 * Continues to be licensed under the MIT License.
 * See <https://opensource.org/licenses/MIT> for full details.
 */

using System.Collections.Generic;
using System.Linq;
using KSP.UI.Screens.Flight.Dialogs;
using LtScience.Utilities;

namespace LtScience.Modules;

/// <summary>
/// A part module that keeps its science results in the part, like a science container: the camera, the radios, the radiation sensor and the Skylab.
/// It holds the stored results, shows them in the stock result dialog with its discard, keep, transmit and lab buttons,
/// and lets stock code (EVA collect, transmitting, labs) see and take them. The modules fill in only what differs.
/// </summary>
public abstract class ScienceDataModule : PartModule, IScienceDataContainer
{
    /// <summary>
    /// Node of a stored result in the part module
    /// </summary>
    protected const string SCIENCE_DATA = "ScienceData";

    /// <summary>
    /// The results stored in the part
    /// </summary>
    protected readonly List<ScienceData> _storedData = [];

    /// <summary>
    /// The result dialog that is open, or null; the Skylab hides it while the game is paused
    /// </summary>
    protected ExperimentsResultDialog _resultDialog;

    #region What the modules fill in

    /// <summary>
    /// Extra text under the result in the dialog (the dose of a radiation measurement or a microbe culture); null for none
    /// </summary>
    /// <param name="data">The stored result</param>
    /// <returns>The localized text, or null</returns>
    protected virtual string ResultText(ScienceData data)
    {
        return null;
    }

    /// <summary>
    /// Whether the result may be transmitted; the film camera says no (and why), its film has to come home
    /// </summary>
    /// <param name="data">The stored result</param>
    /// <returns>True when it may be transmitted</returns>
    protected virtual bool CanTransmit(ScienceData data)
    {
        return true;
    }

    /// <summary>
    /// Called after a result was added or removed; removed is the result that left, null when one was added.
    /// The modules update their part menu or forget what they kept for the result.
    /// </summary>
    /// <param name="removed">The result that left, or null</param>
    protected virtual void StoredDataChanged(ScienceData removed)
    {
    }

    #endregion

    #region Results

    /// <summary>
    /// Shows the stock result dialog for a stored result
    /// </summary>
    /// <param name="data">The stored result</param>
    protected void ShowResult(ScienceData data)
    {
        _resultDialog = ScienceResults.Show(part, data, OnDiscardData, OnKeepData, OnTransmitData, OnSendToLab, ResultText(data));
    }

    /// <summary>
    /// Shows every stored result, one dialog page each
    /// </summary>
    public void ReviewData()
    {
        foreach (ScienceData data in _storedData.ToArray())
            ShowResult(data);
    }

    /// <summary>
    /// Shows one stored result
    /// </summary>
    /// <param name="data">The stored result</param>
    public void ReviewDataItem(ScienceData data)
    {
        ShowResult(data);
    }

    /// <summary>
    /// Gives the stored results to the science container of the Kerbal on EVA; what it refuses (a repeat) stays here.
    /// StoreData calls DumpData for each result it takes.
    /// </summary>
    protected void GiveToEvaKerbal()
    {
        ModuleScienceContainer evaCont = FlightGlobals.ActiveVessel.FindPartModulesImplementing<ModuleScienceContainer>().FirstOrDefault();

        if (evaCont != null && _storedData.Count > 0)
            evaCont.StoreData([this], false);
    }

    /// <summary>
    /// The dialog's discard button: the result is thrown away
    /// </summary>
    /// <param name="data">The stored result</param>
    private void OnDiscardData(ScienceData data)
    {
        _resultDialog = null;
        DumpData(data);
    }

    /// <summary>
    /// The dialog's keep button: the result stays in the part
    /// </summary>
    /// <param name="data">The stored result</param>
    private void OnKeepData(ScienceData data)
    {
        _resultDialog = null;
    }

    /// <summary>
    /// The dialog's transmit button: sends the result with the vessel's best antenna and removes it once sent
    /// </summary>
    /// <param name="data">The stored result</param>
    private void OnTransmitData(ScienceData data)
    {
        _resultDialog = null;

        if (CanTransmit(data) && ScienceResults.Transmit(vessel, data))
            DumpData(data);
    }

    /// <summary>
    /// The dialog's lab button: hands the result to a Mobile Processing Lab on the vessel and removes it once taken
    /// </summary>
    /// <param name="data">The stored result</param>
    private void OnSendToLab(ScienceData data)
    {
        _resultDialog = null;

        if (ScienceResults.SendToLab(this, vessel, data))
            DumpData(data);
    }

    #endregion

    #region IScienceDataContainer

    /// <summary>
    /// The stored results, for stock code (EVA collect, transmitting, labs)
    /// </summary>
    /// <returns>The results</returns>
    public ScienceData[] GetData()
    {
        return [.. _storedData];
    }

    /// <summary>
    /// How many results are stored
    /// </summary>
    /// <returns>The number of results</returns>
    public int GetScienceCount()
    {
        return _storedData.Count;
    }

    /// <summary>
    /// The experiments can run again without a reset
    /// </summary>
    /// <returns>True, unless a module says otherwise</returns>
    public virtual bool IsRerunnable()
    {
        return true;
    }

    /// <summary>
    /// Takes a result back that stock code could not use (a full container, a transmission that failed)
    /// </summary>
    /// <param name="data">The stored result</param>
    public void ReturnData(ScienceData data)
    {
        if (data == null)
            return;

        _storedData.Add(data);
        StoredDataChanged(null);
    }

    /// <summary>
    /// Removes a result: discarded, transmitted, taken by a Kerbal or a lab
    /// </summary>
    /// <param name="data">The stored result</param>
    public void DumpData(ScienceData data)
    {
        _storedData.Remove(data);
        StoredDataChanged(data);
    }

    #endregion

    /// <summary>
    /// The planet or moon this vessel has targeted, if any
    /// </summary>
    /// <returns>The targeted body, or null when the target is no body or nothing is targeted</returns>
    protected CelestialBody TargetBody()
    {
        // In the editor the part has no vessel yet
        if (vessel == null || FlightGlobals.fetch == null)
            return null;

        ITargetable target = vessel.isActiveVessel ? FlightGlobals.fetch.VesselTarget : vessel.targetObject;
        return target as CelestialBody;
    }
}