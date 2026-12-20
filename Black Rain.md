# Echo Room · Black Rain

Extract the Windows archive and open EchoRoom.exe. Use headphones. The game has sudden close-up scares with sharp stereo sound. Start at a comfortable volume.

## Choose a station

| Key | Map | Broadcast |
| --- | --- | --- |
| 1 | The House | Below the Boards · felt piano and missing beats |
| 2 | The Meadow | The Hollow Choir · staggered breath and glass harmonics |
| 5 | The Wedding Floor | Thread for Two · a plucked melody with an out-of-tune double |
| 6 | Black Rain, Hong Kong 18F | Last Lift · a lift chime over a failing compressor |

3 opens Settings and 4 opens Co-op. Tab returns to the menu. Escape quits. Use R after escaping to replay. The solo hunters require Monster enabled. Co-op is exploration with local props. The Meadow has a reflection that responds to a wrong tune. See The Fourth Line.md for all four chapters.

## Finding your way

Walk with WASD. Look with the mouse. Talk to send a scan. A moving object stays where that wave touched it until its echo fades. F3 shows the mic level. Minus and equals adjust sensitivity. Hold H for help. V cuts the picture, including the capture. M toggles the separate danger score in the hunted maps.

Hold either Shift key for silent mode. Speed drops from 1 to 0.25 metres per second. Your footfalls, contact thuds and door handling play at a quarter gain and produce a quarter of the normal echo radius. Voice pings also reach a quarter as far. Release Shift to restore full scans. The radio, ritual bells, thrown decoys and other independent sounds keep their own levels.

Look toward the receiver near the start. E picks it up. Scroll or use [ and ] to adjust it by ten percentage points. At zero it makes no sound or scans. Click to throw and E or right click to drop. A hunter can cut the power to an unattended radio. Turn it back up to resume. Each original 84-second score plays from the physical receiver and moves with it.

## 6 · Black Rain

Tonight the lift is out. Rain is coming in across the open walkway. The chime in the music belongs to a lift that should have stopped hours ago.

First use the service phone in 1801. Stop all three leaks at the wheels in 1803 before calling the stair intercom. The radio is on the parcel shelf to your right. The flats run from 1801 to 1804. Go along the gallery or cut through the connecting back rooms. The last open doorway on your right leads through 1804. Take the opening in its back wall, turn left, and listen for the stair intercom. Stand within two metres and turn the radio to 40% or higher. A strong voice ping works too. Release Shift for the voice route. The answer alerts the blind hunter. Drop or throw the radio, open the door with E and cross the threshold. The gate stays unlocked after capture. With no microphone, hold E at the emergency buzzer after draining the stairs.

## 1 · The House

Use the two recorders and enter the callback number at the east exchange. The Tenant holds his head sideways to listen. His eyes do not track you. Moving a sound away from yourself can draw him off your route. He can open doors, imitate a sound, wait beside a quiet radio and catch you by contact. His first close-up and stereo whisper start on the contact frame.

## 5 · The Wedding Floor

Read the west and east invitations first. At a wedding bell, press E, count the knocks and wait for the high chime. Press E once per knock. A wrong reply calls the bride. Answer both bells and leave through the stair gate. See The Wedding Floor.md for the full rules.

## Production notes

The four radio pieces and stereo attacks use original sound design. The storm and wet footsteps include licensed field recordings listed in AUDIO-CREDITS.txt. No film score, dialogue or film sound was sampled. The Tenant uses the same CC0 MakeHuman base head topology as the bride, with a separate sculpt and shader. The project contains the ready-to-play assets. Tools/Broadcasts.py and Tools/LastEcho.py can regenerate the audio with NumPy and SciPy. See AUDIO-CREDITS.txt for the existing animal recordings.

The open-sided access gallery draws on [HKU's Wah Fu Estate study](https://wahfuestate.hku.hk/modern-archi-in-wah-fu/). This is a fictional building. [OnePoll's survey as reported by Higgypop](https://www.higgypop.com/news/creepiest-horror-movie-theme-songs) and [horror listeners' accounts](https://www.reddit.com/r/horror/comments/1juwv3d/creepiest_soundtracksmusic_in_horror_films/) informed the choices of repeated motifs, damaged recordings and voices. [Facial perception research by MacDorman et al.](https://www.sciencedirect.com/science/article/pii/S0747563208002379) informed the Tenant’s unequal eyes. [Audience reactions to Gonjiam](https://www.reddit.com/r/HorrorMovies/comments/1u40uca/gonjiam_haunted_asylum_2018/) and [the Smile and Barbarian directors' discussion](https://www.gq.com/story/barbarian-smile-zach-cregger-parker-finn-interview) informed the abrupt, close sound.

Unity 6000.6.12f1. Build with BuildEcho.Build. Use -house, -rain, -meadow or -wedding followed by -selftest radio for local smoke tests. Use -wedding -selftest wedding for the full ritual and -house -selftest echo for scan and hunter behaviour. Tests run without opening the microphone.
