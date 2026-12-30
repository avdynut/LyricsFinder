# Lyrixound analytics events

Release and portable builds send events to GA4 Measurement Protocol (`G-23L4SNENEV`) when **Send error reports and usage statistics** is on. Debug builds never send analytics.

Every event includes `app_version`.

## Funnel events

| Event | When | Parameters |
| --- | --- | --- |
| `first_run` | Once per install, on the first launch | — |
| `app_start` | Every launch | — |
| `first_lyrics_shown` | Once, when lyrics are actually visible in the overlay | `seconds_since_first_launch` |
| `paywall_shown` | Paywall opens, after a license refresh | `source`, `paywall_id` |
| `paywall_dismissed` | User closes the paywall without unlocking Pro | `source`, `paywall_id` |
| `purchase_started` | User starts a Microsoft Store purchase | `source`, `paywall_id`, `product_id` |
| `purchase_completed` | Store purchase succeeded **and** the Pro license was verified | `source`, `paywall_id`, `product_id` |
| `purchase_already_owned` | Store reported the add-on was already owned **and** the license was verified | `source`, `paywall_id`, `product_id` |
| `purchase_restored` | Restore found an active Pro license | `source`, `paywall_id`, `product_id` |
| `purchase_cancelled` | User cancelled the Store purchase UI | `source`, `paywall_id`, `product_id` |
| `purchase_failed` | Purchase or restore failed | `source`, `paywall_id`, `product_id`, `reason` |
| `pro_preview_started` | Free user starts a translation or style preview | `feature` (`translation` or `style`) |
| `pro_preview_ended` | Preview ends | `feature`, `reason` (`song_changed`, `closed`, `purchased`, `replaced`, `turned_off`) |

`product_id` is always `LyrixoundPro`.

### `source` values

- `translation`
- `preset`
- `settings`
- `tray`
- `rating_reminder`
- `click_through_tray`
- `click_through_settings`
- `restore`
- `unknown`

### `purchase_failed.reason` values

- `network_error`
- `server_error`
- `license_mismatch`
- `store_unavailable`
- `unknown`

Raw exception text is not sent.

## Existing diagnostic events

| Event | Parameters |
| --- | --- |
| `app_error` | `error_category`, `exception_type`, `error_details` |
| `provider_error` | `provider`, `error_details` |

## GA4 custom dimensions to register

Register these event-scoped custom dimensions:

- `source`
- `paywall_id`
- `product_id`
- `reason`
- `feature`
- `seconds_since_first_launch`
- `app_version`
- `error_category`
- `exception_type`
- `provider`

## Paywall → purchase conversion by source

Use `paywall_id` to join a paywall impression to the purchase that followed it.

1. Count unique `paywall_id` values on `paywall_shown`, grouped by `source`.
2. Count unique `paywall_id` values on `purchase_completed`, grouped by `source`.
3. Conversion for a source = completed purchases / paywall impressions for that source.

```text
paywall_to_purchase(source) =
  unique paywall_id where event = purchase_completed and source = S
  /
  unique paywall_id where event = paywall_shown and source = S
```

Also track:

- Activation: `first_lyrics_shown` / `first_run`
- Paywall reach: unique users with `paywall_shown` / unique users with `first_lyrics_shown`
- Restore recovery: `purchase_restored` and `purchase_already_owned` separately from new `purchase_completed`

If the denominator is 0, leave the rate undefined.
