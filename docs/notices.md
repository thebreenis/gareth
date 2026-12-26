# Notices

The dashboard's **Notices** page manages the HTML shown by the game's notice board. It does not change the game APK.

1. Open the dashboard and choose **Notices**.
2. Enter a title, HTML content, and a start time in UTC. An end time is optional. A notice is visible from its start time until, but not including, its end time. These times use the real clock, not the date selected on the **Game date** page.
3. Save the notice. To add an image, edit the saved notice, upload a PNG, JPEG, or WebP file of at most 2 MB, and save again. The editor inserts the uploaded image's HTML tag for you.
4. Edit a notice to change its content or schedule. Delete removes the notice and its uploaded images.

The editor accepts formatting such as headings, paragraphs, lists, tables, and HTTPS links. The server removes scripts, forms, external images, custom CSS, and unsafe links. Images must be uploaded through the dashboard so the game's notice WebView can load them from the same server.

When no notice is active, the page says there are no notices. The game may still open its notice window automatically; Gareth has not confirmed a server-side switch for that popup. A `gareth-tools dump` includes notices and uploaded images because they are stored in the Gareth database.
