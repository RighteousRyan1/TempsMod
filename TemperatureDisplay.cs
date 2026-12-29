using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace TempsMod;
public class TemperatureDisplay(Player player) {
    public Texture2D Atlas = ModContent.GetInstance<TempsMod>().Assets.Request<Texture2D>("Assets/TempsAtlas", AssetRequestMode.ImmediateLoad).Value;
    public Player TrackedPlayer = player;

    const int SNOWFLAKE_COL = 0;
    const int SNOWFLAKE_DIMS = 13;

    const int GLOBE_COL = 15;
    const int GLOBE_DIMS = 14;

    const int NEUTRAL_ROW = 0;
    const int COOLING_ROW = 15;
    const int HEATING_ROW = 30;

    const int FLAME_COL = 30;
    const int FLAME_DIMS = 14;

    const int INTERNAL_GRAPHICS_DIMS = 12;
    const int INTERNAL_GRAPHICS_COL = 45;
    const int INTERNAL_GRAPHICS_GLOBE_COL = 15;

    const int ARROW_ROW = 45;
    const int ARROW_HEIGHT = 14;
    const int ARROW_WIDTH = 16;

    Rectangle _arrow = new();
    Rectangle _overlay = new();
    Rectangle _border = new();

    public bool IsHovered { get; private set; }


    int _arrowAnimFrame;
    int _arrowAnimTimer;
    bool _arrowAnim;

    public bool ArrowAnimUp;

    bool _isSnowflake;
    bool _isFlame;

    public void AnimateArrow() => _arrowAnim = true;

    public void Update(float tempCelcius, float goalTemp) {
        var tp = TrackedPlayer.GetModPlayer<TempsPlayer>();
        if (goalTemp < tempCelcius - 2f) {
            if (!_arrowAnim) {
                ArrowAnimUp = false;
                AnimateArrow();
            }
        }
        else if (goalTemp > tempCelcius + 2f) {
            if (!_arrowAnim) {
                ArrowAnimUp = true;
                AnimateArrow();
            }
        }

        _isSnowflake = false;
        _isFlame = false;

        if (goalTemp > TempsPlayer.HOT_TEMP && goalTemp < TempsPlayer.SCALD_TEMP) {
            _border = new(GLOBE_COL, HEATING_ROW, GLOBE_DIMS, GLOBE_DIMS);
        }
        else if (goalTemp >= TempsPlayer.SCALD_TEMP) {
            _isFlame = true;
            _border = new(FLAME_COL, HEATING_ROW, FLAME_DIMS, FLAME_DIMS);
        }

        else if (goalTemp < TempsPlayer.COOL_TEMP && goalTemp > TempsPlayer.CHILLY_TEMP) {
            _border = new(GLOBE_COL, COOLING_ROW, GLOBE_DIMS, GLOBE_DIMS);
        }
        else if (goalTemp <= TempsPlayer.CHILLY_TEMP) {
            _isSnowflake = true;
            _border = new(SNOWFLAKE_COL, COOLING_ROW, GLOBE_DIMS, GLOBE_DIMS);
        }
        else {
            _border = new(GLOBE_COL, NEUTRAL_ROW, GLOBE_DIMS, GLOBE_DIMS);
        }

            _overlay = new(INTERNAL_GRAPHICS_COL + tp.TempStateIndex * GLOBE_DIMS, INTERNAL_GRAPHICS_GLOBE_COL, GLOBE_DIMS, GLOBE_DIMS);
        if (_isSnowflake || _isFlame)
            _overlay.Y = 0;
        // update the animation
        if (_arrowAnim) {
            _arrowAnimTimer++;

            if (_arrowAnimTimer % 4 == 0) {
                _arrowAnimFrame++;

                // end the animation after frame 14
                if (_arrowAnimFrame >= 15) {
                    _arrowAnimFrame = 0;
                    _arrowAnimTimer = 0;
                    _arrowAnim = false;
                }
            }
        }

        _arrow = new(1 + _arrowAnimFrame * 16, ARROW_ROW, ARROW_WIDTH, ARROW_HEIGHT);
    }

    public void Draw(Vector2 position, Matrix matrix = default, float scale = 1f) {
        IsHovered = new Rectangle((int)(position.X - GLOBE_DIMS / 2 * scale), 
            (int)(position.Y - GLOBE_DIMS / 2 * scale), 
            (int)(GLOBE_DIMS * scale), (int)(GLOBE_DIMS * scale)).Contains(Main.MouseScreen.ToPoint());

        if (matrix == default) matrix = Main.UIScaleMatrix;
        Main.spriteBatch.End();
        // Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.Default, RasterizerState.CullNone, null, Main.UIScaleMatrix);
        Main.spriteBatch.Begin(default, default, SamplerState.PointClamp, default, default, null, matrix);
        var origin = new Vector2(GLOBE_DIMS) / 2;

        Main.spriteBatch.Draw(Atlas, position, _border, Color.White, 0f, origin, scale, default, 0f);
        Main.spriteBatch.Draw(Atlas, position, _overlay, Color.White, 0f, origin, scale, default, 0f);
        Main.spriteBatch.Draw(Atlas, position, _arrow, Color.White, 0f, origin, scale, ArrowAnimUp ? SpriteEffects.FlipVertically : default, 0f);
        
        Main.spriteBatch.End();
        Main.spriteBatch.Begin(default, default, SamplerState.LinearClamp, default, default, null, Main.UIScaleMatrix);
    }
}
