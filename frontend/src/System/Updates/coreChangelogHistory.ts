/**
 * Reviewed customer-facing highlights for all 36 verified public Core Stable
 * release records available on 23 November 2026.
 *
 * Each version, publish time, release URL, and source body SHA-256 came from
 * the official public GitHub release API. Highlights are shorter editorial
 * paraphrases of that exact version's public release notes; original GitHub
 * release records/assets are preserved. No guessing missing prehistory.
 * New releases are displayed dynamically until reviewed into this snapshot.
 */
export interface VerifiedCoreStableEntry {
  version: string;
  releaseDate: string;
  highlights: string[];
  more: string[];
  sourceUrl: string;
  sourceBodySha256: string;
}

export const verifiedCoreStableHistory: VerifiedCoreStableEntry[] = [
  {
    "version": "1.5.34",
    "releaseDate": "2026-11-23T10:57:26Z",
    "highlights": [
      "Movies Library Import now offers Manage IMDb alongside Manage TMDb.",
      "Review verified TMDb-to-IMDb IDs, or manually search IMDb by title and year."
    ],
    "more": [
      "Linking requires explicit confirmation and rejects stale or duplicate identities.",
      "Adding a secondary IMDb ID preserves TMDb ownership, monitoring, profiles and media."
    ],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.34",
    "sourceBodySha256": "76e8ce591b04c455dad742ee3f86b2386c4ec65f93b6eb08cbf19ca9ff0b5d31"
  },
  {
    "version": "1.5.33",
    "releaseDate": "2026-11-23T09:20:42Z",
    "highlights": [
      "Series metadata refresh works with a valid IMDb or TVDb series ID even if episode IDs are incomplete.",
      "Unmatched episodes remain untouched rather than blocking the entire Series refresh."
    ],
    "more": [
      "Only uniquely verified episode IDs may receive metadata updates; linked files and numbering stay protected."
    ],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.33",
    "sourceBodySha256": "783b1779d1a9d05b034bda12f29890a00e45f7a05c7ead014d62199f9ce88f5c"
  },
  {
    "version": "1.5.32",
    "releaseDate": "2026-11-23T07:08:46Z",
    "highlights": [
      "Safer Series RSS grabbing requires episode identity evidence beyond a provider ID alone.",
      "Completed imports cross-check grab history, episode titles/numbers and release identity."
    ],
    "more": [
      "Ambiguous or malformed identities are rejected; normal quality and replacement checks remain in force."
    ],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.32",
    "sourceBodySha256": "1e4bcc045092377deadbae76b5f78f3896edb239c88d42ebc6a3b3bb5576ffeb"
  },
  {
    "version": "1.5.31",
    "releaseDate": "2026-11-23T03:41:59Z",
    "highlights": [
      "Artwork sync status now follows the selected Series or Movies scope.",
      "Stopping, cancellation, failures and completion no longer inherit the other manager's status."
    ],
    "more": [],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.31",
    "sourceBodySha256": "b9900446a3ef2d07c5ad0619c54a15f3cd829ed037ca05f052562ff6c357a9d3"
  },
  {
    "version": "1.5.30",
    "releaseDate": "2026-11-22T11:18:16Z",
    "highlights": [
      "Updates aligns MVArtwork update and install indicators beside Changelog.",
      "The component actions retain consistent layouts on mobile and desktop."
    ],
    "more": [],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.30",
    "sourceBodySha256": "3a06a47a566d7bf530cc2c39a234be2ef62b1452c9c22027cffa7cecca269daf"
  },
  {
    "version": "1.5.29",
    "releaseDate": "2026-11-22T10:44:07Z",
    "highlights": [
      "Series and Movies Library Import gain compact neon Library Tools controls.",
      "Series Manage TVDb can apply a selected batch of already-verified missing-ID matches.",
      "Updates gains grouped inline Core changelogs and Artwork gains manager-specific sync controls."
    ],
    "more": [
      "Release-profile copy actions and safe settings buttons share the compact styling."
    ],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.29",
    "sourceBodySha256": "de09d1c2e04c0a35936c24f4cd2a6e8837c13f1e8700f8f15eb1715d81df5700"
  },
  {
    "version": "1.5.28",
    "releaseDate": "2026-11-22T07:33:59Z",
    "highlights": [
      "Series IMDb/TVDb title pages focus on missing IDs, with an option to inspect already-linked titles.",
      "Candidate searches are loaded only as needed rather than automatically for every row.",
      "Ultra Compact layouts and simpler title-match controls improve navigation."
    ],
    "more": [
      "Provider candidates display title, year and ID without repeated status text."
    ],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.28",
    "sourceBodySha256": "66bbb7bfe6ee0176d64dc069bf117651db99fb7c70bccb63a401826633aae843"
  },
  {
    "version": "1.5.27",
    "releaseDate": "2026-11-22T06:11:38Z",
    "highlights": [
      "Series title-management pages now audit existing folders and both primary-provider types.",
      "IMDb and TVDb suggestions use folder title/year evidence and explicit manual selection.",
      "Protected primary identities cannot be changed from the secondary-ID review tools."
    ],
    "more": [
      "Metadata-source badges regain distinct provider styling."
    ],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.27",
    "sourceBodySha256": "e3fccd84ac8228ca12277af73866cd00338e89b323bae65427eb0efa8963803c"
  },
  {
    "version": "1.5.26",
    "releaseDate": "2026-11-22T04:32:42Z",
    "highlights": [
      "Series and Movies detail pages show separate metadata and artwork provider badges.",
      "Movies Library Import adds Manage TMDb for IMDb-managed films missing artwork IDs.",
      "TMDb artwork links require corroborated identity and compatible year."
    ],
    "more": [
      "Linking a TMDb artwork ID never switches IMDb ownership or changes existing media."
    ],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.26",
    "sourceBodySha256": "8e6bf8b07520056431162f26659b57e6d88da44e1e93dd78d4ec9143d02c1aa6"
  },
  {
    "version": "1.5.25",
    "releaseDate": "2026-11-22T03:24:32Z",
    "highlights": [
      "Series Library Import now houses Manage IMDb and Manage TVDb side by side.",
      "System log files show readable file sizes alongside timestamps.",
      "System Updates simplifies its version display and grouped changelog."
    ],
    "more": [
      "Old duplicate Series metadata-source entry points were removed."
    ],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.25",
    "sourceBodySha256": "fd6a27654455bbd3a3b80ce8c8adb91750354b8daef551848db4ee3c9d5404a2"
  },
  {
    "version": "1.5.24",
    "releaseDate": "2026-11-22T02:00:12Z",
    "highlights": [
      "IMDb-owned Series can use independently verified IMDb episode identities without relying on TVDb.",
      "Wanted > Missing includes eligible episodes without air dates, with cautious automatic searching.",
      "Series gains a manual queue for missing secondary IMDb IDs."
    ],
    "more": [
      "Continuing Series and future-dated episodes retain conservative search limits."
    ],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.24",
    "sourceBodySha256": "51b05409727150d2ff448be821786f473a8e14bce4ef51669968cbbff2364d42"
  },
  {
    "version": "1.5.23",
    "releaseDate": "2026-11-21T13:24:08Z",
    "highlights": [
      "TVDb remains the default Series provider; IMDb fallback requires verified evidence.",
      "IMDb-owned Series receive metadata from IMDb, with narrowly verified TVDb air-date assistance.",
      "IMDb-owned Movies use IMDb metadata while TMDb remains the default Movie provider."
    ],
    "more": [
      "A transient TVDb lookup failure no longer silently changes Series ownership."
    ],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.23",
    "sourceBodySha256": "3f50ad0a834f1201f5d9061777c0a7602f152a3d994e58e2bff8c728e844b328"
  },
  {
    "version": "1.5.22",
    "releaseDate": "2026-11-21T07:58:11Z",
    "highlights": [
      "New Series default to TVDb and new Movies to TMDb; IMDb stays an optional fallback.",
      "Native Sonarr/Radarr imports retain canonical provider IDs and imported library settings.",
      "Series Manage TVDb provides a persistent reviewed queue for missing IDs."
    ],
    "more": [
      "TMDb-managed Movies can be found and refreshed without requiring IMDb IDs."
    ],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.22",
    "sourceBodySha256": "fb6bccfffb9a0e627dd46e901652e64f13ae0ae2046106467281fdfd5ab0a7c9"
  },
  {
    "version": "1.5.21",
    "releaseDate": "2026-11-21T04:53:17Z",
    "highlights": [
      "Missing IMDb episode dates can inherit a TVDb date only when independent identity evidence agrees.",
      "Series source changes now show read-only verification previews before confirmation.",
      "Updates changelog and the Series poster inventory display improve."
    ],
    "more": [
      "Audited fallback dates remain reversible when the saved evidence is unchanged."
    ],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.21",
    "sourceBodySha256": "c6eb8513dfe316d255e4af4ead0bf63cfa5a817c728748e9660c6a69a9de9b32"
  },
  {
    "version": "1.5.20",
    "releaseDate": "2026-11-21T02:25:27Z",
    "highlights": [
      "TVDb date fallback focuses the review on episodes needing attention.",
      "Verify All can approve only currently validated missing dates with one confirmation.",
      "Approvals can be individually undone from an expanded history."
    ],
    "more": [
      "Backend rechecks the entire snapshot and rejects conflicting episode identities before applying dates."
    ],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.20",
    "sourceBodySha256": "c36aa4b411e2144d88e9358777fd545ff667bbe888092561fa0240803f151dd2"
  },
  {
    "version": "1.5.19",
    "releaseDate": "2026-11-20T20:44:04Z",
    "highlights": [
      "TVDb date fallback now lists every eligible IMDb-managed Series in a searchable queue.",
      "Each Series row opens its own date preview or approval history.",
      "Selecting or previewing does not change episode metadata."
    ],
    "more": [],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.19",
    "sourceBodySha256": "5a1b150e570a46e2309ca116714318596551330d1cfaec92a5d2531f404bfd26"
  },
  {
    "version": "1.5.18",
    "releaseDate": "2026-11-20T11:53:33Z",
    "highlights": [
      "IMDb-owned Series can review missing air dates against verified TVDb episode evidence.",
      "Library Import adds manual TVDb fallback review with guarded date-only approval and undo.",
      "Series deletion correctly refreshes cached root-folder and import lists."
    ],
    "more": [
      "Existing IMDb identities, episode numbering, monitoring and files are preserved."
    ],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.18",
    "sourceBodySha256": "e1e1c90a4b3e4fed307995dbd34d9ba66fd9dc7ae74af3a4e5c4b7ffc494a2f0"
  },
  {
    "version": "1.5.17",
    "releaseDate": "2026-11-19T14:36:59Z",
    "highlights": [
      "Updates shows independent API status beside Changelog and refreshes component status during jobs.",
      "Completion checks the installed version rather than assuming an accepted update succeeded.",
      "Backup and recovery help text distinguishes Core from independent components."
    ],
    "more": [
      "Old successful MVArtwork job notices no longer linger on the Updates page."
    ],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.17",
    "sourceBodySha256": "03128fe227bdae32edfe5a23633bdda57a218cd97ac917e1d4e18650fa42edbd"
  },
  {
    "version": "1.5.16",
    "releaseDate": "2026-11-19T11:31:05Z",
    "highlights": [
      "Core recovery preserves the new host's configured independent API connection.",
      "Restores continue preserving Series and Movies settings and Core-owned cached files.",
      "Version labels hide the redundant trailing .0."
    ],
    "more": [
      "Full Core restore still uses its own restored credentials and original host settings."
    ],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.16",
    "sourceBodySha256": "247b3fb0d90b8f04b91ea898baec4c5cd4c2158a958fb6dc52d7b50b95eaa5ea"
  },
  {
    "version": "1.5.15",
    "releaseDate": "2026-11-19T06:31:14Z",
    "highlights": [
      "Core backup UI clearly separates its database, artwork cache and persistent custom data.",
      "Portable recovery ZIPs can be exported directly to the browser and restored after integrity checks.",
      "Backup size estimates show measured and estimated values without redundant saved copies."
    ],
    "more": [
      "Storage checks reject operations that cannot fit safe temporary staging."
    ],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.15",
    "sourceBodySha256": "074dd750d5562002a527488cf87b81b7c03111d8f8a33a32c053bf5c23285aa2"
  },
  {
    "version": "1.5.14",
    "releaseDate": "2026-11-19T04:35:39Z",
    "highlights": [
      "Backups now show actual uncompressed size and a separately labeled estimated ZIP size.",
      "Bounded read-only sampling makes large Core database and artwork estimates practical."
    ],
    "more": [
      "Unavailable estimates are reported as unknown rather than invented."
    ],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.14",
    "sourceBodySha256": "689e7cb8cc3d82c09efa0b93911c76a4250fc1cc2165207cbb98ee59d8b175fc"
  },
  {
    "version": "1.5.13",
    "releaseDate": "2026-11-19T01:00:36Z",
    "highlights": [
      "The detached native updater now ships with its own .NET runtime.",
      "Release packaging rejects missing host libraries and invalid updater runtime configurations."
    ],
    "more": [
      "An extracted updater can self-test without system-wide .NET."
    ],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.13",
    "sourceBodySha256": "18a9811f28eee564055cb28a204702cfe595550e21f222703ee7528b1f303080"
  },
  {
    "version": "1.5.12",
    "releaseDate": "2026-11-18T08:56:55Z",
    "highlights": [
      "Backup and restore support individually selected Core and independent component archives.",
      "Portable recovery bundles include an explicit manifest and SHA-256 checks.",
      "Progress and component-size estimates are shown while backups or restores run."
    ],
    "more": [
      "API and artwork restoration stay under their respective independent component workflows."
    ],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.12",
    "sourceBodySha256": "3bb628c38f8885981a1666352bcaf3d30e035c0531c0ff88144cae2f62bfc5d7"
  },
  {
    "version": "1.5.11",
    "releaseDate": "2026-11-18T06:19:32Z",
    "highlights": [
      "Settings labels across Series, Movies, the API and System use consistent cyan theme styling.",
      "Movie and Series media-management forms align their inputs and help controls.",
      "Updates and API Overview remove redundant headings and improve button alignment."
    ],
    "more": [],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.11",
    "sourceBodySha256": "49af28438e5b71694de4d88e0f98212b8e516a3041e0e91edcd8ce606107a867"
  },
  {
    "version": "1.5.10",
    "releaseDate": "2026-11-18T04:26:16Z",
    "highlights": [
      "API Overview and artwork management use a consistent responsive content width.",
      "Artwork filters and result tables display more cleanly on desktop, tablet and mobile."
    ],
    "more": [
      "Connection testing and independent API controls retain their existing behavior."
    ],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.10",
    "sourceBodySha256": "88b5189e4b624d9e3ea7a0321fab212cdd87bdbe63754b294b67e0129316a363"
  },
  {
    "version": "1.5.9",
    "releaseDate": "2026-11-17T12:50:01Z",
    "highlights": [
      "Core installation progress appears inline on Updates with automatic reconnect monitoring.",
      "The interface reloads only after the new installed version is verified.",
      "System About replaces its old Support archive panel with compact Credits."
    ],
    "more": [],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.9",
    "sourceBodySha256": "eb55a28deedc104c1a7dcc63d38d3cd4881caa9c30aed47498995dc0504474dc"
  },
  {
    "version": "1.5.8",
    "releaseDate": "2026-11-17T11:56:47Z",
    "highlights": [
      "System About adds the official documentation forum and clarifies support channels.",
      "The About page adopts a compact, responsive dark-and-cyan layout."
    ],
    "more": [
      "Diagnostic ZIP generation retains its privacy and redaction safeguards."
    ],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.8",
    "sourceBodySha256": "0f4e36bb1e08fcaa7df5289dc1bfd30ca960f28daf8a88dad9475ed49ca1d8f2"
  },
  {
    "version": "1.5.7",
    "releaseDate": "2026-11-17T11:07:08Z",
    "highlights": [
      "Updates moves availability indicators beside the relevant Changelog actions.",
      "Install progress and delayed reconnect status are clearer, with a retry control.",
      "Core changelog and post-update notes share a safe full-text renderer."
    ],
    "more": [],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.7",
    "sourceBodySha256": "4c449a5da95c2a67b37bb652184ec77ae5e00c2b02a42446a93a13f217befd09"
  },
  {
    "version": "1.5.6",
    "releaseDate": "2026-11-17T10:19:02Z",
    "highlights": [
      "One Check for updates action refreshes Core, independent API and MVArtwork status.",
      "Redundant component-specific checking and reinstall controls were removed.",
      "Independent component actions stay available only for verified eligible releases."
    ],
    "more": [
      "API connection settings move to the independent API Overview page."
    ],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.6",
    "sourceBodySha256": "5aa7bb0f2b449df530c1050c5a5c737f3f91f5945392dcfd58c7e04640100dbc"
  },
  {
    "version": "1.5.5",
    "releaseDate": "2026-11-17T09:33:25Z",
    "highlights": [
      "Updates checks Core, independent API and MVArtwork together.",
      "Component availability and update buttons align better on narrow screens.",
      "Global UI title controls and Artwork help text improve alignment."
    ],
    "more": [],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.5",
    "sourceBodySha256": "547a3834580837114ec96d325025843e1bd57ff104758957c91165048197129c"
  },
  {
    "version": "1.5.4",
    "releaseDate": "2026-11-17T08:18:38Z",
    "highlights": [
      "MVArtwork update progress now follows the independent API job status reliably.",
      "Rejected and completed updates show accurate feedback without repeated update requests.",
      "System and API settings layouts receive responsive alignment fixes."
    ],
    "more": [],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.4",
    "sourceBodySha256": "0b8b593bea19379839abf2523b8bb885723a126e03361ff80fd992747fe0a8bf"
  },
  {
    "version": "1.5.3",
    "releaseDate": "2026-11-17T06:16:05Z",
    "highlights": [
      "UI, backup and IMDb scheduling controls gain more consistent field alignment.",
      "Series and Movies History now display a Size column by default.",
      "API Overview puts Save Connection beside Test Connection."
    ],
    "more": [],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.3",
    "sourceBodySha256": "330486841862f25625fb15a629ce2c78dcbfe158b58f791bf3e42e30d0861a2d"
  },
  {
    "version": "1.5.2",
    "releaseDate": "2026-11-17T04:30:51Z",
    "highlights": [
      "Settings forms and color pickers align consistently across screen sizes.",
      "Updates moves the optional pre-update backup control beneath installation actions.",
      "API Overview and IMDb scheduling inputs receive layout improvements."
    ],
    "more": [],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.2",
    "sourceBodySha256": "173abdc546fed44945253d669f57abebfc445c620d855301d131c1e52ec73d51"
  },
  {
    "version": "1.5.1",
    "releaseDate": "2026-11-17T02:38:34Z",
    "highlights": [
      "Series, Movies, API and System interfaces receive consistent responsive theme styling.",
      "Controls gain accessible labels, keyboard navigation and improved contrast.",
      "API key forms and browser clipboard operations give more reliable feedback."
    ],
    "more": [
      "Database sizes display Unavailable instead of a misleading zero when unknown."
    ],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.1",
    "sourceBodySha256": "4c7de442a36a89c95e96ea032044601dc66814c5a0abf3cd0921cbc1c243a769"
  },
  {
    "version": "1.5.0",
    "releaseDate": "2026-11-16T10:50:42Z",
    "highlights": [
      "Stable native Core moves to one verified official release channel and GitHub update source.",
      "Updates separates Core, independent API and MVArtwork changelogs and actions.",
      "Connection checks and update validation improve without changing product ownership."
    ],
    "more": [
      "Public GitHub Atom release discovery replaces anonymous rate-limited API enumeration."
    ],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.5.0",
    "sourceBodySha256": "eef322730f6e46167b46c598cee4ad9d803d2ca93d7fa3754dc188650c917fab"
  },
  {
    "version": "1.0.76",
    "releaseDate": "2026-11-12T08:36:41Z",
    "highlights": [
      "First official native Stable baseline for Debian 13 Proxmox LXC installation.",
      "Installer manifests and immutable native artifacts are SHA-256 verified.",
      "Series IMDb parent correction and responsive library-review improvements are included."
    ],
    "more": [
      "Installer permissions and optional root SSH prompt handling are corrected."
    ],
    "sourceUrl": "https://github.com/zemerdon/media-vision-native/releases/tag/v1.0.76",
    "sourceBodySha256": "f7cf0713f79e1e721942ec1217ef3b9b9f7a3815dec5f223c082714c758c1769"
  }
];
