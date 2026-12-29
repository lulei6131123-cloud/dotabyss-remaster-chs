using System;
using System.Reflection;
using Cysharp.Threading.Tasks;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppSystem.Collections.Generic;
using Il2CppSystem.Threading;
using Project;
using Project.Home;
using Project.Home.Mission;
using Project.IdleExploration.Top;
using Project.Master.NoaMessagePack;
using Project.MissionPopup;
using UnityEngine;
using SubViewController = Project.IdleExploration.Top.SubViewController;

using Object = UnityEngine.Object;
namespace AbyssSniff.Patches;

public static class ExplorationMissionBadgeFixPatch
{
	private const string HarmonyId = "com.abysssniff.explorationmissionbadgefix";

	private static Harmony _harmony;

	private static SubViewController _view;

	private static IntPtr _viewPointer;

	private static EncounterQuestMissionPopupDataService _service;

	private static UniTask<MissionPopupModel>.Awaiter _awaiter;

	private static long _missionTermId;

	private static bool _refreshRequested;

	private static bool _hasServerResult;

	private static bool _hasUnreceivedReward;

	private static float _nextAttemptAt;

	private static GameObject _homeMissionBadgeTemplate;

	private static GameObject _missionBadgeObject;

	private static bool _ownsMissionBadge;

	private static bool _badgeResolved;

	private static bool _missingTemplateLogged;

	private static bool _battleClearRefreshPending;

	private static long _battleClearRefreshNotBeforeUtcTicks;

	private static IntPtr _encounterMissionControllerPointer;

	private static IntPtr _encounterMissionPopupPointer;

	public static void Initialize()
	{
		//IL_0239: Unknown result type (might be due to invalid IL or missing references)
		//IL_0243: Expected O, but got Unknown
		//IL_025a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0267: Expected O, but got Unknown
		//IL_027f: Unknown result type (might be due to invalid IL or missing references)
		//IL_028c: Expected O, but got Unknown
		//IL_029d: Unknown result type (might be due to invalid IL or missing references)
		//IL_02a4: Expected O, but got Unknown
		//IL_02f2: Unknown result type (might be due to invalid IL or missing references)
		//IL_02ff: Expected O, but got Unknown
		//IL_0318: Unknown result type (might be due to invalid IL or missing references)
		//IL_0325: Expected O, but got Unknown
		//IL_033e: Unknown result type (might be due to invalid IL or missing references)
		//IL_034b: Expected O, but got Unknown
		try
		{
			MethodInfo methodInfo = AccessTools.Method(typeof(SubViewController), "OnEnable", (Type[])null, (Type[])null);
			MethodInfo methodInfo2 = AccessTools.Method(typeof(SubViewController), "OnUpdate", (Type[])null, (Type[])null);
			MethodInfo methodInfo3 = AccessTools.Method(typeof(ButtonView), "Initialize", (Type[])null, (Type[])null);
			MethodInfo methodInfo4 = AccessTools.Method(typeof(ButtonView), "UpdateView", (Type[])null, (Type[])null);
			MethodInfo methodInfo5 = AccessTools.Method(typeof(MissionPopupController), "CreateEncounterQuestMissionPopupController", (Type[])null, (Type[])null);
			MethodInfo methodInfo6 = AccessTools.Method(typeof(MissionPopupController), "InitializePopupAsync", (Type[])null, (Type[])null);
			MethodInfo methodInfo7 = AccessTools.Method(typeof(MissionPopup), "UpdateView", new Type[1] { typeof(MissionPopupModel) }, (Type[])null);
			if (methodInfo == null || methodInfo2 == null || (methodInfo3 == null && methodInfo4 == null) || methodInfo5 == null || methodInfo6 == null || methodInfo7 == null)
			{
				Plugin.ErrorBoth($"[MissionBadgeFix] install failed: OnEnable={((methodInfo != null) ? "OK" : "missing")}, OnUpdate={((methodInfo2 != null) ? "OK" : "missing")}, Home.Initialize={((methodInfo3 != null) ? "OK" : "missing")}, Home.UpdateView={((methodInfo4 != null) ? "OK" : "missing")}, EncounterFactory={((methodInfo5 != null) ? "OK" : "missing")}, Popup.Initialize={((methodInfo6 != null) ? "OK" : "missing")}, Popup.UpdateView={((methodInfo7 != null) ? "OK" : "missing")}");
			}
			else
			{
				_harmony = new Harmony("com.abysssniff.explorationmissionbadgefix");
				_harmony.Patch((MethodBase)methodInfo, (HarmonyMethod)null, new HarmonyMethod(typeof(ExplorationMissionBadgeFixPatch), "Post_OnEnable", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
				_harmony.Patch((MethodBase)methodInfo2, (HarmonyMethod)null, new HarmonyMethod(typeof(ExplorationMissionBadgeFixPatch), "Post_OnUpdate", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
				HarmonyMethod val = new HarmonyMethod(typeof(ExplorationMissionBadgeFixPatch), "Post_HomeButtonView", (Type[])null);
				if (methodInfo3 != null)
				{
					_harmony.Patch((MethodBase)methodInfo3, (HarmonyMethod)null, val, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
				}
				if (methodInfo4 != null)
				{
					_harmony.Patch((MethodBase)methodInfo4, (HarmonyMethod)null, val, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
				}
				_harmony.Patch((MethodBase)methodInfo5, (HarmonyMethod)null, new HarmonyMethod(typeof(ExplorationMissionBadgeFixPatch), "Post_CreateEncounterMissionPopupController", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
				_harmony.Patch((MethodBase)methodInfo6, (HarmonyMethod)null, new HarmonyMethod(typeof(ExplorationMissionBadgeFixPatch), "Post_InitializeMissionPopup", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
				_harmony.Patch((MethodBase)methodInfo7, (HarmonyMethod)null, new HarmonyMethod(typeof(ExplorationMissionBadgeFixPatch), "Post_UpdateMissionPopupView", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
				Plugin.WarnBoth("[MissionBadgeFix] installed v4: initial + clear-battle refresh, popup-model claim sync; no reward-receive hooks or polling.");
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[MissionBadgeFix] install failed: " + ex);
		}
	}

	private static void Post_HomeButtonView(ButtonView __instance)
	{
		try
		{
			CaptureHomeMissionBadge(__instance);
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[MissionBadgeFix] home badge capture failed: " + ex.Message);
		}
	}

	private static void CaptureHomeMissionBadge(ButtonView view)
	{
		if (!((Object)(object)_homeMissionBadgeTemplate != (Object)null))
		{
			object obj;
			if (view == null)
			{
				obj = null;
			}
			else
			{
				Project.Home.ButtonView.ButtonWithBadge mission = view._mission;
				obj = ((mission != null) ? mission._badge : null);
			}
			GameObject val = (GameObject)obj;
			if (!((Object)(object)val == (Object)null))
			{
				_homeMissionBadgeTemplate = Object.Instantiate<GameObject>(val);
				((Object)_homeMissionBadgeTemplate).name = "HomeMissionBadgeTemplate_AbyssSniff";
				_homeMissionBadgeTemplate.transform.SetParent((Transform)null, false);
				_homeMissionBadgeTemplate.SetActive(false);
				Object.DontDestroyOnLoad((Object)(object)_homeMissionBadgeTemplate);
				_missingTemplateLogged = false;
				Plugin.WarnBoth("[MissionBadgeFix] captured real Home Mission badge template from '" + GetPath(val.transform) + "'.");
			}
		}
	}

	public static void NotifyBattleClearRequest()
	{
		_battleClearRefreshNotBeforeUtcTicks = DateTime.UtcNow.AddSeconds(3.0).Ticks;
		_battleClearRefreshPending = true;
		Plugin.LogBoth("[MissionBadgeFix] clear-battle request observed; one refresh armed for exploration return.");
	}

	private static void Post_CreateEncounterMissionPopupController(MissionPopupController __result)
	{
		try
		{
			_encounterMissionControllerPointer = ((__result != null) ? ((Il2CppObjectBase)__result).Pointer : IntPtr.Zero);
			_encounterMissionPopupPointer = IntPtr.Zero;
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[MissionBadgeFix] encounter popup controller capture failed: " + ex.Message);
		}
	}

	private static void Post_InitializeMissionPopup(MissionPopupController __instance, MissionPopup popup)
	{
		try
		{
			if (__instance != null && !(((Il2CppObjectBase)__instance).Pointer != _encounterMissionControllerPointer))
			{
				_encounterMissionPopupPointer = ((popup != null) ? ((Il2CppObjectBase)popup).Pointer : IntPtr.Zero);
				Plugin.LogBoth("[MissionBadgeFix] bound encounter mission popup for claim-state sync.");
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[MissionBadgeFix] encounter popup bind failed: " + ex.Message);
		}
	}

	private static void Post_UpdateMissionPopupView(MissionPopup __instance, MissionPopupModel model)
	{
		try
		{
			if (!((Object)(object)__instance == (Object)null) && !(((Il2CppObjectBase)__instance).Pointer != _encounterMissionPopupPointer))
			{
				int num = CountUnreceived(model);
				_hasUnreceivedReward = num > 0;
				_hasServerResult = true;
				if ((Object)(object)_view != (Object)null)
				{
					ApplyBadge(_view, _hasUnreceivedReward);
				}
				Plugin.WarnBoth($"[MissionBadgeFix] encounter popup model unreceived={num}; badge={(_hasUnreceivedReward ? "ON" : "OFF")} (no extra API request).");
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[MissionBadgeFix] popup model sync failed: " + ex.Message);
		}
	}

	private static void Post_OnEnable(SubViewController __instance)
	{
		try
		{
			if (_viewPointer != ((Il2CppObjectBase)__instance).Pointer)
			{
				Reset(__instance);
			}
			_refreshRequested = true;
			_nextAttemptAt = 0f;
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[MissionBadgeFix] OnEnable failed: " + ex.Message);
		}
	}

	private static void Post_OnUpdate(SubViewController __instance)
	{
		try
		{
			if (_viewPointer != ((Il2CppObjectBase)__instance).Pointer)
			{
				Reset(__instance);
			}
			MEncounterCampaigns mEncounterCampaign = __instance._mEncounterCampaign;
			long num = ((mEncounterCampaign != null) ? mEncounterCampaign.m_mission_term_id : 0);
			if (num != _missionTermId)
			{
				_missionTermId = num;
				_refreshRequested = num > 0;
				_hasServerResult = false;
				_hasUnreceivedReward = false;
				_awaiter = null;
				_service = null;
			}
			if (_battleClearRefreshPending && DateTime.UtcNow.Ticks >= _battleClearRefreshNotBeforeUtcTicks && num > 0)
			{
				_battleClearRefreshPending = false;
				_refreshRequested = true;
				_nextAttemptAt = 0f;
				Plugin.LogBoth("[MissionBadgeFix] exploration returned after clear-battle; refreshing mission state once.");
			}
			CompletePendingRequest(__instance);
			if (_hasServerResult)
			{
				ApplyBadge(__instance, _hasUnreceivedReward);
			}
			if (_awaiter == null && _refreshRequested && num > 0 && Time.realtimeSinceStartup >= _nextAttemptAt)
			{
				StartRequest(num);
			}
		}
		catch (Exception ex)
		{
			_awaiter = null;
			_service = null;
			_refreshRequested = _missionTermId > 0;
			_nextAttemptAt = Time.realtimeSinceStartup + 5f;
			Plugin.ErrorBoth("[MissionBadgeFix] update failed: " + ex.Message);
		}
	}

	private static void StartRequest(long missionTermId)
	{
		//IL_0007: Unknown result type (might be due to invalid IL or missing references)
		//IL_0011: Expected O, but got Unknown
		_refreshRequested = false;
		_service = new EncounterQuestMissionPopupDataService(missionTermId);
		_awaiter = ((MissionPopupDataServiceBase)_service).CreateModelAsync(CancellationToken.None).GetAwaiter();
		Plugin.LogBoth($"[MissionBadgeFix] checking mission term={missionTermId} for unreceived rewards.");
	}

	private static void CompletePendingRequest(SubViewController view)
	{
		if (_awaiter != null && _awaiter.IsCompleted)
		{
			MissionPopupModel result;
			try
			{
				result = _awaiter.GetResult();
			}
			finally
			{
				_awaiter = null;
				_service = null;
			}
			int num = CountUnreceived(result);
			_hasUnreceivedReward = num > 0;
			_hasServerResult = true;
			ApplyBadge(view, _hasUnreceivedReward);
			Plugin.WarnBoth($"[MissionBadgeFix] term={_missionTermId} unreceived={num}; badge={(_hasUnreceivedReward ? "ON" : "OFF")}.");
		}
	}

	private static int CountUnreceived(MissionPopupModel popupModel)
	{
		//IL_0046: Unknown result type (might be due to invalid IL or missing references)
		//IL_004c: Invalid comparison between Unknown and I4
		int num = 0;
		List<MissionModel> val = ((popupModel != null) ? popupModel.MissionModels : null);
		if (val == null)
		{
			return 0;
		}
		for (int i = 0; i < val.Count; i++)
		{
			MissionModel obj = val[i];
			List<MissionCellModel> val2 = ((obj != null) ? obj.MissionCellModels : null);
			if (val2 == null)
			{
				continue;
			}
			for (int j = 0; j < val2.Count; j++)
			{
				if (val2[j] != null && (int)val2[j].StatusType == 1)
				{
					num++;
				}
			}
		}
		return num;
	}

	private static void ApplyBadge(SubViewController view, bool active)
	{
		GameObject val = ResolveMissionBadge(view);
		if ((Object)(object)val != (Object)null && val.activeSelf != active)
		{
			val.SetActive(active);
		}
	}

	private static GameObject ResolveMissionBadge(SubViewController view)
	{
		//IL_0161: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f0: Unknown result type (might be due to invalid IL or missing references)
		//IL_0105: Unknown result type (might be due to invalid IL or missing references)
		//IL_011a: Unknown result type (might be due to invalid IL or missing references)
		//IL_012f: Unknown result type (might be due to invalid IL or missing references)
		//IL_013a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0145: Unknown result type (might be due to invalid IL or missing references)
		if (_badgeResolved)
		{
			return _missionBadgeObject;
		}
		object obj;
		if (view == null)
		{
			obj = null;
		}
		else
		{
			AppButton encounterMissionButton = view._encounterMissionButton;
			obj = ((encounterMissionButton != null) ? ((Component)encounterMissionButton).transform : null);
		}
		Transform val = (Transform)obj;
		if ((Object)(object)_homeMissionBadgeTemplate == (Object)null || (Object)(object)val == (Object)null)
		{
			if (!_missingTemplateLogged)
			{
				_missingTemplateLogged = true;
				Plugin.ErrorBoth($"[MissionBadgeFix] cannot create exploration badge: homeTemplate={(Object)(object)_homeMissionBadgeTemplate != (Object)null}, missionButton={(Object)(object)val != (Object)null}.");
			}
			return null;
		}
		_missionBadgeObject = Object.Instantiate<GameObject>(_homeMissionBadgeTemplate, val, false);
		((Object)_missionBadgeObject).name = "MissionRewardBadge_AbyssSniff";
		_ownsMissionBadge = true;
		_badgeResolved = true;
		RectTransform component = _missionBadgeObject.GetComponent<RectTransform>();
		if ((Object)(object)component != (Object)null)
		{
			component.anchorMin = new Vector2(0f, 1f);
			component.anchorMax = new Vector2(0f, 1f);
			component.pivot = new Vector2(0.5f, 0.5f);
			component.anchoredPosition = new Vector2(6f, -6f);
			((Transform)component).localRotation = Quaternion.identity;
			((Transform)component).localScale = Vector3.one;
			((Transform)component).SetAsLastSibling();
		}
		else
		{
			_missionBadgeObject.transform.localPosition = Vector3.zero;
		}
		Plugin.WarnBoth("[MissionBadgeFix] cloned real Home Mission red dot under exploration button '" + GetPath(val) + "'.");
		return _missionBadgeObject;
	}

	private static string GetPath(Transform transform)
	{
		if ((Object)(object)transform == (Object)null)
		{
			return "<null>";
		}
		string text = ((Object)transform).name;
		Transform parent = transform.parent;
		int num = 0;
		while ((Object)(object)parent != (Object)null && num++ < 12)
		{
			text = ((Object)parent).name + "/" + text;
			parent = parent.parent;
		}
		return text;
	}

	private static void Reset(SubViewController view)
	{
		if (_ownsMissionBadge && (Object)(object)_missionBadgeObject != (Object)null)
		{
			Object.Destroy((Object)(object)_missionBadgeObject);
		}
		_view = view;
		_viewPointer = ((view != null) ? ((Il2CppObjectBase)view).Pointer : IntPtr.Zero);
		_service = null;
		_awaiter = null;
		_missionTermId = 0L;
		_refreshRequested = (Object)(object)view != (Object)null;
		_hasServerResult = false;
		_hasUnreceivedReward = false;
		_nextAttemptAt = 0f;
		_missionBadgeObject = null;
		_ownsMissionBadge = false;
		_badgeResolved = false;
	}
}
