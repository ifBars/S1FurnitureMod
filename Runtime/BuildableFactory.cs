using System;
using System.Collections.Generic;
using System.Linq;
using MelonLoader;
using ScheduleOne.DevUtilities;
using ScheduleOne.ItemFramework;
using ScheduleOne.UI.Shop;
using ScheduleOne.EntityFramework;
using UnityEngine;

namespace FurnitureMod.Runtime
{
	public class BuildableFactory
	{
		private readonly MelonLogger.Instance _logger;
		private readonly AssetBundle _bundle;
		private readonly string _assetName;

		public BuildableFactory(AssetBundle bundle, string assetName, MelonLogger.Instance logger)
		{
			_bundle = bundle;
			_assetName = assetName;
			_logger = logger;
		}

		public BuildableItemDefinition CreateFromTemplate(string id, string displayName, EShopCategory shopCategory)
		{
			var template = PickTemplate();
			if (template == null)
			{
				_logger?.Warning("No BuildableItemDefinition template found");
				return null;
			}
			var runtimeBuilt = CreateRuntimeBuiltItemPrefab(template.BuiltItem);
			if (runtimeBuilt == null)
			{
				return null;
			}
			var def = ScriptableObject.CreateInstance<BuildableItemDefinition>();
			def.Name = displayName;
			def.Description = template.Description;
			def.ID = id;
			def.Icon = template.Icon;
			def.Category = EItemCategory.Furniture;
			def.StackLimit = template.StackLimit;
			def.Equippable = template.Equippable;
			def.CustomItemUI = template.CustomItemUI;
			def.CustomInfoContent = template.CustomInfoContent;
			def.BuiltItem = runtimeBuilt.GetComponent<BuildableItem>();
			def.BuildSoundType = template.BuildSoundType;
			def.BasePurchasePrice = Mathf.Max(50f, (template as StorableItemDefinition)?.BasePurchasePrice ?? 100f);
			def.ResellMultiplier = (template as StorableItemDefinition)?.ResellMultiplier ?? 0.5f;
			def.RequiresLevelToPurchase = false;
			def.ShopCategories = new List<ShopListing.CategoryInstance> { new ShopListing.CategoryInstance { Category = shopCategory } };
			return def;
		}

		private BuildableItemDefinition PickTemplate()
		{
			var all = Singleton<ScheduleOne.Registry>.Instance.GetAllItems();
			return all
				.OfType<BuildableItemDefinition>()
				.Where(x => x != null && x.BuiltItem != null && x.Equippable != null)
				.OrderByDescending(x =>
				{
					try
					{
						var goName = x.BuiltItem.gameObject.name ?? string.Empty;
						return goName.IndexOf("bed", StringComparison.OrdinalIgnoreCase) >= 0 ? 2 : 1;
					}
					catch { return 0; }
				})
				.FirstOrDefault();
		}

		private GameObject CreateRuntimeBuiltItemPrefab(BuildableItem templateBuiltItem)
		{
			try
			{
				var clone = UnityEngine.Object.Instantiate(templateBuiltItem.gameObject);
				clone.name = "FM_BuiltItem_Auto";
				var cloneBuildable = clone.GetComponent<BuildableItem>();
				if (cloneBuildable == null)
				{
					_logger?.Error("Template clone missing BuildableItem component");
					UnityEngine.Object.Destroy(clone);
					return null;
				}
				// disable template visuals
				try
				{
					var renderers = clone.GetComponentsInChildren<MeshRenderer>(true);
					foreach (var r in renderers) r.enabled = false;
				}
				catch { }
				// add our model
				GameObject meshPrefab = null;
				try { meshPrefab = _bundle?.LoadAsset<GameObject>(_assetName); }
				catch (Exception ex) { _logger?.Error($"Error loading mesh '{_assetName}': {ex.Message}"); }
				if (meshPrefab != null)
				{
					var model = UnityEngine.Object.Instantiate(meshPrefab);
					model.name = "FM_Model";
					model.transform.SetParent(cloneBuildable.transform, worldPositionStays: false);
					model.transform.localPosition = Vector3.zero;
					model.transform.localRotation = Quaternion.identity;
					model.transform.localScale = Vector3.one;
					try
					{
						var newRenderers = model.GetComponentsInChildren<MeshRenderer>(true);
						if (cloneBuildable.MeshesToCull == null) cloneBuildable.MeshesToCull = new List<MeshRenderer>();
						foreach (var r in newRenderers) if (!cloneBuildable.MeshesToCull.Contains(r)) cloneBuildable.MeshesToCull.Add(r);
					}
					catch { }
				}
				clone.SetActive(false);
				return clone;
			}
			catch (Exception ex)
			{
				_logger?.Error($"CreateRuntimeBuiltItemPrefab failed: {ex.Message}");
				return null;
			}
		}
	}
}


