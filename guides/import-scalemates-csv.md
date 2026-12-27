# How to Import Your Scalemates Stash into a Windows App

Bring your Scalemates My stash CSV into Stash & Bench, check which kits will be added and avoid duplicate copies when you retry an import.

## Keep the original export

Download the **My stash** CSV from Scalemates and keep an untouched copy. If the spreadsheet app on your PC opens CSV files automatically, close it without saving. This keeps dates, kit numbers and column names in their original form.

If you already have a collection in Stash & Bench, [make a database backup](../manual/backup-and-restore.html#create-a-backup) first. The import adds kits to the catalog on this PC. Later edits on Scalemates won’t update those records.

## Check the file before adding kits

1. Open **Import** under **Utilities** and choose **Select Scalemates CSV**.
2. Choose **Status for imported kits**. The default is **Backlog**. For a file of unstarted kits you already own, you might prefer **Stash**.
3. Read **Pre-import validation**. At this point you can inspect invalid rows and missing links without saving anything.

![Check the validation counts and your chosen status before starting the import.](import-validation)

If the header fails validation, compare it with the [required Scalemates columns](../manual/import-and-export.html#required-csv-columns). Even unused columns need their original headings. Check price and date formats on any rejected rows.

## Decide how to handle identical boxes

Suppose the file contains two copies of the same kit with the same link. You already imported one. Stash & Bench uses the link and counts copies, so importing the file adds the second copy. Running it again with both copies present adds neither.

A row with no link is harder to match. Leave **Include rows without links** off for the first pass. If you can supply the missing link, fix the row in a working copy and reselect the file. If you deliberately include unlinked kits, select **Validate selected file** and remember that another retry can add those kits again.

## Check the result before retrying

Select **Import validated rows**. Review **Imported**, **Already imported** and **Invalid**, then use **Export error report (CSV)** to locate rows that need attention.

![Use the result counts and error report to decide which records need another look.](import-results)

An interrupted import keeps the kits it already saved. Reselect the corrected CSV so the app reads the new contents, then validate again. Finally, open **Kits** and search for a familiar manufacturer code to check the result.

If a row says **1/24** and your catalog has only **1:24**, the kit uses **1:24** even if that scale is inactive. If both spellings exist, the importer uses the exact match. Once the import finishes, you can [merge the two spellings](../manual/summary-and-lookups.html#enter-and-understand-scales) without combining any kits.

The [import reference](../manual/import-and-export.html#scalemates-field-mapping) shows where each value ends up, including shelf and box details in the memo.
