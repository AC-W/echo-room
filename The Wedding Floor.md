# Echo Room · The Wedding Floor

Open EchoRoom.exe and press **5**. The original House, Meadow, Settings and Co-op are still on keys 1–4. For direct launch use `EchoRoom.exe -wedding`. Tab returns to the title. Escape quits.

## Sixth floor

A family prepared a wedding banquet in a tenement. When nobody came, they folded the guests out of paper and locked the stair gate. The bride is still knocking. This is an original ghost story set on a fictional Hong Kong wedding floor.

Walk with WASD and use the mouse to look. Speak to send a wave. The loudest sound during each interval sets its range. Your footsteps show the ground under you. Images of the bride, cat, doors and guests stay where the wave found them. F3 shows the microphone level. Minus and equals adjust sensitivity. V turns off the picture, including the capture. M toggles music. Hold H for help.

Read a paper invitation at each end of the hall. Follow the chimes. Two open doorways with paired lanterns lead to the bells. **Press E at a bell, count the wooden knocks, and wait for the high chime.** Tap E once per knock. The count varies. If you answer early, miss the count or leave, the bride rushes to the bell. You can slip through the adjoining flats or throw a decoy. A correct answer stays solved after capture. Open the east stair gate with E after both replies. R plays the floor again after escape.

E also reads the paper invitations, opens doors, pets the cat and picks up objects. Click to throw, right-click or E to drop. Scroll or use brackets to change the radio volume. With the bucket, hold F to pour and press R to scoop.

The bride hunts in solo play with Monster enabled in Settings. The invitations and bell challenge still open the gate with the hunter disabled. The map includes a sudden close-up and sound on capture.

## Project

Unity 6000.6.12f1, built with the existing BuildEcho.Build editor method. The Windows build and source include the generated meshes and audio. No asset generation step is required.

* Run `EchoRoom.exe -batchmode -force-d3d11 -wedding -selftest wedding -logFile wedding.log` to test the bells, capture, return and escape without opening the microphone. For the capture frames use `-wedding -selftest last`. Frames are under the Unity persistent data directory for Demo/Echo Room.
* Tools/WeddingSounds.py and Tools/LastEcho.py generate original audio using Python, NumPy and SciPy. The capture uses a stereo track. No dialogue, footage or sound was sampled from a film.
* The mask adapts the [MakeHuman CC0 base mesh](https://www.makehumancommunity.org/about/license.html). Its original credits include Data Collection AB, Joel Palmius and Jonas Hauquier. Tools/WeddingMask.py accepts the base.obj file as its argument. The robe, crown, veil, thread, guests and set details are generated in Unity.
* See Assets/Resources/Acoustic/CREDITS.txt in the source project or AUDIO-CREDITS.txt in the Windows archive for the original game's recordings.
