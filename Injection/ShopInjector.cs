using System;
using System.Linq;
using System.Reflection;
using MelonLoader;
using ScheduleOne.ItemFramework;
using ScheduleOne.UI.Shop;
using UnityEngine;

namespace FurnitureMod.Injection
{
	public class ShopInjector
	{
		private readonly MelonLogger.Instance _logger;
		private readonly BuildableItemDefinition _definition;
		private bool _injected;

		public ShopInjector(BuildableItemDefinition definition, MelonLogger.Instance logger)
		{
			_definition = definition;
			_logger = logger;
		}

		public void TryInject()
		{
			if (_injected || _definition == null)
			{
				return;
			}
			var shops = ShopInterface.AllShops;
			if (shops == null || shops.Count == 0)
			{
				return;
			}
			var target = shops
				.Where(s => s != null && s.GetType() != typeof(ClothingShopInterface))
				.OrderByDescending(s =>
				{
					try
					{
						int score = 0;
						foreach (var l in s.Listings)
						{
							if (l?.Item == null) continue;
							if (l.Item.Category == EItemCategory.Furniture || l.Item.Category == EItemCategory.Decoration) score += 2;
							var name = l.Item.Name ?? string.Empty;
							if (name.IndexOf("safe", StringComparison.OrdinalIgnoreCase) >= 0) score += 3;
							if (name.IndexOf("shelf", StringComparison.OrdinalIgnoreCase) >= 0) score += 2;
							if (name.IndexOf("gold", StringComparison.OrdinalIgnoreCase) >= 0) score += 1;
						}
						return score;
					}
					catch { return 0; }
				})
				.FirstOrDefault();

			if (target == null)
			{
				return;
			}
			if (target.GetListing(_definition.ID) != null)
			{
				_injected = true;
				return;
			}
			try
			{
				var listing = new ShopListing
				{
					Item = _definition,
					LimitedStock = false,
					DefaultStock = -1,
					RestockRate = ShopListing.ERestockRate.Never,
					CanBeDelivered = true,
				};
				target.Listings.Add(listing);
				listing.Initialize(target);
				listing.Restock(network: false);

				var mi = typeof(ShopInterface).GetMethod("CreateListingUI", BindingFlags.Instance | BindingFlags.NonPublic);
				mi?.Invoke(target, new object[] { listing });

				var refreshMethod = typeof(ShopInterface).GetMethod("RefreshShownItems", BindingFlags.Instance | BindingFlags.NonPublic);
				refreshMethod?.Invoke(target, null);

				_injected = true;
				_logger?.Msg($"Injected '{_definition.Name}' into shop '{target.ShopName}' ({target.ShopCode}).");
			}
			catch (Exception ex)
			{
				_logger?.Error($"Shop injection failed: {ex.Message}");
			}
		}
	}
}


