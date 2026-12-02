# Feature parity

Comparison with the [Energize Android app](https://codeberg.org/epinez/Energize).

Legend: `✅` available, `◐` partial or different, `No` not available.

| Feature | Android | Desktop | Notes |
| --- | :---: | :---: | --- |
| Food and nutrition tracking | ✅ | ✅ | Calories, macros and micronutrients |
| Daily totals and date navigation | ✅ | ✅ | Previous/next day and Today |
| Custom foods | ✅ | ✅ | Stored locally with SQLite |
| Serving sizes and exact amounts | ✅ | ✅ | Editing by grams or named serving |
| Offline food databases | ✅ | ✅ | Ciqual and Swiss Food Composition Database |
| Open Food Facts search | ✅ | ✅ | Online branded product search |
| Multi-word search | ◐ | ✅ | Terms match across names and brands |
| Barcode lookup | ✅ | ◐ | Lookup service exists; scanner UI is not built |
| Meal grouping | ✅ | ✅ | Foods logged together form a meal group |
| Reusable meal templates | No | ✅ | Save meals and add them later |
| Meal servings | No | ✅ | Choose serving type and quantity when adding |
| Quick add | ✅ | ✅ | Search, add and drag foods |
| Drag and drop | ◐ | ✅ | Reorder items and move foods between meals |
| Copy and paste days | No | ✅ | Copy tracked foods to another date |
| Multi-select | No | ✅ | Ctrl+A, Ctrl+C and Ctrl+V |
| Nutrition profile and targets | ✅ | ✅ | Body values, activity and macro split |
| Mifflin-St Jeor calculator | ✅ | ✅ | Includes calculation details |
| Micronutrient targets | ✅ | ✅ | Vitamins, minerals, fats and other targets |
| Introduction wizard | ✅ | ✅ | Sources and personal targets |
| Plain JSON backup | No | ✅ | Energize-compatible export |
| Encrypted backup | ✅ | ✅ | AES backup import and export |
| Backup merge and replace | ✅ | ✅ | Merge updates matching IDs |
| Remote backup server | ✅ | No | Not planned for the desktop build |
| Charts and long-term analytics | ✅ | No | Not implemented |
| Tray icon and close to tray | No | ✅ | Windows-specific |
| Start with Windows | No | ✅ | Per-user setting |
| Per-user installer | No | ✅ | No administrator rights required |
| Linux desktop | No | ◐ | Avalonia version planned |
| Localization | ✅ | ◐ | English and French labels; code-generated text still needs translation |

## Save compatibility

Energize Desktop encrypted exports are fully compatible with Energize. Plain JSON exports cannot be imported by the Android app.
