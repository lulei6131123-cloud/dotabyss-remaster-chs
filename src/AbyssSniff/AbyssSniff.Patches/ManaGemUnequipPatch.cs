using System;
using System.Text;
using AbyssSniff.Reroll;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppSystem;
using Il2CppSystem.Collections.Generic;
using Project.Outgame.UIParts;
using Project.Party;
using Project.Party.ManaGemSelect;
using Project.Party.Top;
using UnityEngine;
using UnityEngine.EventSystems;
using SubViewController = Project.Party.ManaGemSelect.SubViewController;

using Object = UnityEngine.Object;
using Exception = System.Exception;
using StringComparison = System.StringComparison;
namespace AbyssSniff.Patches;

public static class ManaGemUnequipPatch
{
	private sealed class PendingUnequip
	{
		public int Slot;

		public long TManaGemId;

		public long MManaGemId;

		public string Name;

		public string Source;

		public bool ConfirmClicked;

		public float ConfirmClickedAt;
	}

	private static PendingUnequip _pending;

	private static float _nextControllerSweep;

	private static SubViewController _controller;

	private static bool _awaitingSaveVerification;

	private static long _removedMManaGemId;

	private static int _removedSlot;

	public static void Initialize()
	{
		_pending = null;
		_controller = null;
		_awaitingSaveVerification = false;
		Plugin.WarnBoth("[ManaGemUnequip] v3 installed: single-slot PartyModel removal; no ManaGemSelect UI methods are patched and no request is rewritten.");
	}

	public static void Tick()
	{
		try
		{
			if (Time.unscaledTime >= _nextControllerSweep)
			{
				_nextControllerSweep = Time.unscaledTime + 0.2f;
				SubViewController val = FindActive<SubViewController>();
				if (IsAlive((Il2CppObjectBase)(object)val))
				{
					_controller = val;
				}
				else
				{
					_controller = null;
					PendingUnequip pending = _pending;
					if (pending != null && pending.ConfirmClicked)
					{
						TryApplyPendingToPartyModel();
					}
					else if (_pending != null)
					{
						ClearPending("selection screen closed without plugin-confirm", showToast: false);
					}
				}
			}
			if (!Input.GetMouseButtonDown(0) || !IsAlive((Il2CppObjectBase)(object)_controller))
			{
				return;
			}
			List<RaycastResult> val2 = RaycastPointer();
			if (val2 == null || val2.Count == 0)
			{
				return;
			}
			int num = FindHitEquippedSlot(_controller, val2);
			if (num >= 0)
			{
				ArmFromSlot(_controller, num, "equipped-slot");
			}
			else if (HitSelectedScrollThumbnail(_controller, val2))
			{
				ArmFromSlot(_controller, _controller._selectManaGemIndex, "selected-thumbnail");
			}
			else
			{
				if (_pending == null)
				{
					return;
				}
				Project.Party.ManaGemSelect.ButtonView buttonView = _controller._buttonView;
				if (HitButton(val2, (Component)(object)((buttonView != null) ? buttonView._confirm : null)))
				{
					_pending.ConfirmClicked = true;
					_pending.ConfirmClickedAt = Time.unscaledTime;
					Plugin.WarnBoth($"[ManaGemUnequip] CHILD_CONFIRM slot={_pending.Slot}; waiting for Party.Top before applying single-slot removal.");
				}
				else
				{
					Project.Party.ManaGemSelect.ButtonView buttonView2 = _controller._buttonView;
					if (HitButton(val2, (Component)(object)((buttonView2 != null) ? buttonView2._cancel : null)))
					{
						ClearPending("child cancel clicked", showToast: true);
					}
					else if (HitWithin(val2, ((Component)_controller._scrollView).transform))
					{
						ClearPending("different thumbnail selected", showToast: true);
					}
				}
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[ManaGemUnequip] click/model observer failed open: " + ex);
		}
	}

	public static void ObserveOutgoingRequest(byte[] data)
	{
		if (!_awaitingSaveVerification || data == null)
		{
			return;
		}
		try
		{
			string @string = Encoding.UTF8.GetString(data);
			if (@string.TrimStart().StartsWith("{") && @string.Contains("party", StringComparison.OrdinalIgnoreCase) && @string.Contains("mana_gem", StringComparison.OrdinalIgnoreCase))
			{
				bool value = @string.Contains(_removedMManaGemId.ToString(), StringComparison.Ordinal);
				Plugin.WarnBoth($"[ManaGemUnequip] SAVE_REQUEST observed len={data.Length} slot={_removedSlot} removedMId={_removedMManaGemId} presentAnywhere={value}; request left native/unmodified.");
				_awaitingSaveVerification = false;
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[ManaGemUnequip] save-request observation failed: " + ex.Message);
		}
	}

	private static void TryApplyPendingToPartyModel()
	{
		//IL_0225: Unknown result type (might be due to invalid IL or missing references)
		//IL_0230: Expected O, but got Unknown
		PendingUnequip pending = _pending;
		if (pending == null || !pending.ConfirmClicked)
		{
			return;
		}
		if (Time.unscaledTime - pending.ConfirmClickedAt > 5f)
		{
			Plugin.ErrorBoth($"[ManaGemUnequip] APPLY timeout: Party.Top did not become active for slot={pending.Slot}; no model changed.");
			ClearPending("top transition timeout", showToast: true);
			return;
		}
		Project.Party.Top.SubViewController val = FindActive<Project.Party.Top.SubViewController>();
		if (!IsAlive((Il2CppObjectBase)(object)val))
		{
			return;
		}
		try
		{
			TopModel topModel = ((PartySubViewControllerBase)val)._topModel;
			PartyModel val2 = ((topModel != null) ? topModel.PartyModel : null);
			Dictionary<int, ManaGemModel> val3 = ((val2 != null) ? val2.PartyManaGemModels : null);
			if (val2 == null || val3 == null)
			{
				Plugin.ErrorBoth("[ManaGemUnequip] APPLY failed open: Party.Top model/dictionary missing.");
				ClearPending("top model missing", showToast: true);
				return;
			}
			int num = FindMatchingManaGemKey(val3, pending);
			if (num < 0)
			{
				Plugin.ErrorBoth($"[ManaGemUnequip] APPLY failed open: exact gem not found in PartyModel slot={pending.Slot} t={pending.TManaGemId} m={pending.MManaGemId}.");
				ClearPending("exact party gem missing", showToast: true);
				return;
			}
			int num2 = val2.PartyCharacterModels?.Count ?? (-1);
			int count = val3.Count;
			bool flag = val3.Remove(num);
			int num3 = val2.PartyCharacterModels?.Count ?? (-1);
			if (!flag || num3 != num2)
			{
				Plugin.ErrorBoth($"[ManaGemUnequip] APPLY invariant failed: removed={flag} characters={num2}->{num3}; no character cleanup was requested.");
				ClearPending("model invariant failed", showToast: true);
				return;
			}
			val.UpdateView((Object)null);
			bool flag2 = val._changeDecisionModel == null || val._changeDecisionModel.HasChange(val2);
			if ((Object)val._buttonView != (Object)null)
			{
				val._buttonView.SetConfirmInteractable(flag2);
			}
			_removedMManaGemId = pending.MManaGemId;
			_removedSlot = num;
			_awaitingSaveVerification = true;
			Plugin.WarnBoth($"[ManaGemUnequip] PARTY_MODEL_REMOVED key={num} requestedSlot={pending.Slot} name='{pending.Name}' t={pending.TManaGemId} m={pending.MManaGemId}; mana={count}->{val3.Count}; characters={num2}->{num3}; hasChange={flag2}. Press main 登录 to save.");
			_pending = null;
				ToastOverlay.Show("水晶已卸下；请按主画面的「登录」保存");
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[ManaGemUnequip] APPLY failed: " + ex);
			ClearPending("apply exception", showToast: true);
		}
	}

	private static int FindMatchingManaGemKey(Dictionary<int, ManaGemModel> manaGems, PendingUnequip pending)
	{
		ManaGemModel model = default(ManaGemModel);
		if (manaGems.TryGetValue(pending.Slot, out model) && Matches(model, pending))
		{
			return pending.Slot;
		}
		var enumerator = manaGems.GetEnumerator();
		while (enumerator.MoveNext())
		{
			KeyValuePair<int, ManaGemModel> current = enumerator.Current;
			if (Matches(current.Value, pending))
			{
				return current.Key;
			}
		}
		return -1;
	}

	private static bool Matches(ManaGemModel model, PendingUnequip pending)
	{
		if (model != null && model.TManaGemId == pending.TManaGemId)
		{
			return model.MManaGemId == pending.MManaGemId;
		}
		return false;
	}

	private static void ArmFromSlot(SubViewController controller, int slot, string source)
	{
		if (slot >= 0 && slot <= 2 && ((controller != null) ? controller._equippingManaGemViewModel : null) != null)
		{
			ManaGemThumbnailModel manaGemThumbnailModel = controller._equippingManaGemViewModel.GetManaGemThumbnailModel(slot);
			ManaGemSimpleThumbnailModel val = ((manaGemThumbnailModel != null) ? manaGemThumbnailModel.ManaGemSimpleThumbnailModel : null);
			if (val != null && val.TManaGemId > 0 && val.MManaGemId > 0)
			{
				_pending = new PendingUnequip
				{
					Slot = slot,
					TManaGemId = val.TManaGemId,
					MManaGemId = val.MManaGemId,
					Name = (string.IsNullOrEmpty(val.Name) ? "?" : val.Name),
					Source = source
				};
				Plugin.WarnBoth($"[ManaGemUnequip] ARMED slot={slot} source={source} name='{_pending.Name}' t={_pending.TManaGemId} m={_pending.MManaGemId}; press child 确定.");
				ToastOverlay.Show("卸下待确认：" + _pending.Name + "（按「确定」返回）");
			}
		}
	}

	private static T FindActive<T>() where T : Il2CppObjectBase
	{
		Il2CppReferenceArray<Object> val = HookProfiler.Sweep(Il2CppType.Of<T>());
		if (val == null)
		{
			return default(T);
		}
		int length = ((Il2CppArrayBase<Object>)(object)val).Length;
		for (int i = 0; i < length; i++)
		{
			try
			{
				T val2 = ((Il2CppObjectBase)((Il2CppArrayBase<Object>)(object)val)[i]).TryCast<T>();
				if (IsAlive((Il2CppObjectBase)(object)val2))
				{
					return val2;
				}
			}
			catch
			{
			}
		}
		return default(T);
	}

	private static bool IsAlive(Il2CppObjectBase item)
	{
		//IL_000e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0019: Expected O, but got Unknown
		//IL_0021: Unknown result type (might be due to invalid IL or missing references)
		//IL_002c: Expected O, but got Unknown
		try
		{
			Component val = ((item != null) ? item.TryCast<Component>() : null);
			return (Object)val != (Object)null && (Object)val.gameObject != (Object)null && val.gameObject.activeInHierarchy;
		}
		catch
		{
			return false;
		}
	}

	private static List<RaycastResult> RaycastPointer()
	{
		//IL_0007: Unknown result type (might be due to invalid IL or missing references)
		//IL_0012: Expected O, but got Unknown
		//IL_0017: Unknown result type (might be due to invalid IL or missing references)
		//IL_001c: Unknown result type (might be due to invalid IL or missing references)
		//IL_001d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0022: Unknown result type (might be due to invalid IL or missing references)
		//IL_002d: Expected O, but got Unknown
		EventSystem current = EventSystem.current;
		if ((Object)current == (Object)null)
		{
			return null;
		}
		PointerEventData val = new PointerEventData(current)
		{
			position = Input.mousePosition
		};
		List<RaycastResult> val2 = new List<RaycastResult>();
		current.RaycastAll(val, val2);
		return val2;
	}

	private static int FindHitEquippedSlot(SubViewController controller, List<RaycastResult> hits)
	{
		//IL_0008: Unknown result type (might be due to invalid IL or missing references)
		//IL_0013: Expected O, but got Unknown
		//IL_0040: Unknown result type (might be due to invalid IL or missing references)
		//IL_004b: Expected O, but got Unknown
		EquippingManaGemView equippingManaGemView = controller._equippingManaGemView;
		if ((Object)equippingManaGemView == (Object)null)
		{
			return -1;
		}
		SelectableView[] array = (SelectableView[])(object)new SelectableView[3] { equippingManaGemView._frontManaGem, equippingManaGemView._backManaGem, equippingManaGemView._healerAndSupporterManaGem };
		for (int i = 0; i < array.Length; i++)
		{
			if ((Object)array[i] != (Object)null && HitWithin(hits, GetSelectableRoot(array[i])))
			{
				return i;
			}
		}
		return -1;
	}

	private static Transform GetSelectableRoot(SelectableView selectable)
	{
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		//IL_0011: Expected O, but got Unknown
		try
		{
			if ((Object)selectable._viewObject != (Object)null)
			{
				return selectable._viewObject.transform;
			}
		}
		catch
		{
		}
		return ((Component)selectable).transform;
	}

	private static bool HitSelectedScrollThumbnail(SubViewController controller, List<RaycastResult> hits)
	{
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		//IL_0011: Expected O, but got Unknown
		//IL_0033: Unknown result type (might be due to invalid IL or missing references)
		//IL_003e: Expected O, but got Unknown
		//IL_0057: Unknown result type (might be due to invalid IL or missing references)
		//IL_0062: Expected O, but got Unknown
		if ((Object)controller._scrollView == (Object)null)
		{
			return false;
		}
		Transform transform = ((Component)controller._scrollView).transform;
		for (int i = 0; i < hits.Count; i++)
		{
			GameObject gameObject = hits[i].gameObject;
			if ((Object)gameObject == (Object)null || !IsWithin(gameObject.transform, transform))
			{
				continue;
			}
			try
			{
				SelectableView componentInParent = gameObject.GetComponentInParent<SelectableView>();
				if ((Object)componentInParent != (Object)null && componentInParent.IsSelected)
				{
					return true;
				}
			}
			catch
			{
			}
		}
		return false;
	}

	private static bool HitButton(List<RaycastResult> hits, Component button)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_000c: Expected O, but got Unknown
		if ((Object)button != (Object)null)
		{
			return HitWithin(hits, button.transform);
		}
		return false;
	}

	private static bool HitWithin(List<RaycastResult> hits, Transform root)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_000c: Expected O, but got Unknown
		//IL_0022: Unknown result type (might be due to invalid IL or missing references)
		//IL_002d: Expected O, but got Unknown
		if ((Object)root == (Object)null)
		{
			return false;
		}
		for (int i = 0; i < hits.Count; i++)
		{
			GameObject gameObject = hits[i].gameObject;
			if ((Object)gameObject != (Object)null && IsWithin(gameObject.transform, root))
			{
				return true;
			}
		}
		return false;
	}

	private static bool IsWithin(Transform child, Transform root)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_000c: Expected O, but got Unknown
		//IL_000f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0015: Unknown result type (might be due to invalid IL or missing references)
		//IL_001f: Expected O, but got Unknown
		//IL_001f: Expected O, but got Unknown
		if ((Object)child != (Object)null)
		{
			if (!((Object)child == (Object)root))
			{
				return child.IsChildOf(root);
			}
			return true;
		}
		return false;
	}

	private static void ClearPending(string reason, bool showToast)
	{
		if (_pending != null)
		{
			Plugin.LogBoth($"[ManaGemUnequip] pending cleared: {reason}; slot={_pending.Slot},t={_pending.TManaGemId},m={_pending.MManaGemId},source={_pending.Source}");
			_pending = null;
			if (showToast)
			{
				ToastOverlay.Show("已取消卸下");
			}
		}
	}
}
