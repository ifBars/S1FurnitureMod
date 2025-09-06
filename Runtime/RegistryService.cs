using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using MelonLoader;
using ScheduleOne;
using ScheduleOne.DevUtilities;
using ScheduleOne.ItemFramework;
using ScheduleOne.UI.Shop;
using UnityEngine;

namespace FurnitureMod.Runtime
{
	public class RegistryService
	{
		private readonly MelonLogger.Instance _logger;
		private readonly Func<BuildableItemDefinition> _factory;
		private readonly string _itemId;
		public BuildableItemDefinition Definition { get; private set; }
		public bool Registered { get; private set; }

		public RegistryService(string itemId, Func<BuildableItemDefinition> factory, MelonLogger.Instance logger)
		{
			_itemId = itemId;
			_factory = factory;
			_logger = logger;
		}

		public void EnsureRegistered()
		{
			try
			{
				if (Registered && Registry.ItemExists(_itemId))
				{
					Definition = Registry.GetItem<BuildableItemDefinition>(_itemId);
					return;
				}
				var existing = Registry.GetItem<BuildableItemDefinition>(_itemId);
				if (existing != null)
				{
					Definition = existing;
					Registered = true;
					return;
				}
				Definition = _factory();
				if (Definition != null)
				{
					Singleton<Registry>.Instance.AddToRegistry(Definition);
					Registered = true;
					_logger?.Msg($"Registered item '{Definition.Name}' ({Definition.ID})");
				}
			}
			catch (Exception ex)
			{
				_logger?.Error($"EnsureRegistered failed: {ex.Message}");
			}
		}
	}
}


