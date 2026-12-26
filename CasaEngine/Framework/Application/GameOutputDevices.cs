using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Media;

namespace CasaEngine.Framework.Application;

/// <summary>The outputs of the machine a game starts outside the services of the engine, and that go on without it.</summary>
internal interface IGameOutputDevices
{
    void StopVibration();

    void StopMusic();
}

/// <summary>The game pads and the media player of the machine.</summary>
internal sealed class GameOutputDevices : IGameOutputDevices
{
    public void StopVibration()
    {
        for (var player = PlayerIndex.One; player <= PlayerIndex.Four; player++)
        {
            Microsoft.Xna.Framework.Input.GamePad.SetVibration(player, 0f, 0f);
        }
    }

    public void StopMusic()
    {
        if (MediaPlayer.State != MediaState.Stopped)
        {
            MediaPlayer.Stop();
        }
    }
}
