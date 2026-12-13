using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MCCheatChecker
{
	public class SnowOverlay : Control
	{
		private struct Snowflake
		{
			public float X;
			public float Y;
			public float Speed;
			public float Drift;
			public float Size;
			public float Opacity;
		}

		private Snowflake[] _particles;
		private readonly Timer _timer;
		private readonly Random _random = new Random();
		private int _particleCount = 100;

		public int ParticleCount
		{
			get { return _particleCount; }
			set
			{
				int clamped = ClampCount(value);
				if (clamped != _particleCount)
				{
					_particleCount = clamped;
					ResizeParticles();
				}
			}
		}

		public float SnowSpeed { get; set; }

		public float DriftAmplitude { get; set; }

		public Color SnowColor { get; set; }

		public float MaxOpacity { get; set; }

		public SnowOverlay()
		{
			SnowSpeed = 1.5f;
			DriftAmplitude = 30f;
			SnowColor = Color.FromArgb(255, 255, 255);
			MaxOpacity = 0.8f;
			DoubleBuffered = true;
			InitializeStyles();
			_particles = new Snowflake[0];
			ResizeParticles();
			_timer = new Timer();
			_timer.Interval = 32;
			_timer.Tick += Timer_Tick;
			Resize += SnowOverlay_Resize;
			VisibleChanged += SnowOverlay_VisibleChanged;
			HandleCreated += SnowOverlay_HandleCreated;
		}

		protected override void OnPaintBackground(PaintEventArgs e)
		{
			// Прозрачный фон: форма видна сквозь оверлей, рисуются только снежинки.
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			// Оверлей не перехватывает ввод — форма остаётся интерактивной.
		}

		protected override void OnClick(EventArgs e)
		{
		}

		private static int ClampCount(int count)
		{
			if (count < 10) return 10;
			if (count > 500) return 500;
			return count;
		}

		private void InitializeStyles()
		{
			SetStyle(ControlStyles.UserPaint, true);
			SetStyle(ControlStyles.AllPaintingInWmPaint, true);
			SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
			SetStyle(ControlStyles.ResizeRedraw, true);
		}

		private void SnowOverlay_HandleCreated(object sender, EventArgs e)
		{
			ResetParticles();
			_timer.Start();
		}

		private void SnowOverlay_VisibleChanged(object sender, EventArgs e)
		{
			if (Visible)
			{
				ResetParticles();
				_timer.Start();
			}
			else
			{
				_timer.Stop();
			}
		}

		private void SnowOverlay_Resize(object sender, EventArgs e)
		{
			ResetParticles();
		}

		private void ResizeParticles()
		{
			if (_particleCount <= 0)
			{
				_particles = new Snowflake[0];
				return;
			}

			Array.Resize(ref _particles, _particleCount);
		}

		private void ResetParticles()
		{
			if (_particles == null || _particleCount <= 0)
				return;

			for (int i = 0; i < _particles.Length; i++)
			{
				_particles[i] = new Snowflake
				{
					X = GetRandomX(),
					Y = GetRandomY(),
					Speed = GetRandomSpeed(),
					Drift = GetRandomDrift(),
					Size = GetRandomSize(),
					Opacity = GetRandomOpacity()
				};
			}
		}

		private float GetRandomX()
		{
			return (float)(_random.NextDouble() * Width);
		}

		private float GetRandomY()
		{
			return (float)_random.NextDouble() * Height;
		}

		private float GetRandomSpeed()
		{
			return (float)(_random.NextDouble() * SnowSpeed + 0.5f);
		}

		private float GetRandomDrift()
		{
			return (float)(_random.NextDouble() * DriftAmplitude - DriftAmplitude / 2);
		}

		private float GetRandomSize()
		{
			return (float)(_random.NextDouble() * 4 + 2);
		}

		private float GetRandomOpacity()
		{
			return (float)(_random.NextDouble() * MaxOpacity);
		}

		private void Timer_Tick(object sender, EventArgs e)
		{
			UpdateParticles();
			Invalidate();
		}

		private void UpdateParticles()
		{
			if (_particles == null)
				return;

			for (int i = 0; i < _particles.Length; i++)
			{
				Snowflake particle = _particles[i];
				particle.Y += particle.Speed;
				particle.X += particle.Drift * 0.01f;

				if (particle.Y > Height)
				{
					particle.Y = 0;
					particle.X = GetRandomX();
				}

				if (particle.X < 0)
					particle.X = Width;
				else if (particle.X > Width)
					particle.X = 0;

				_particles[i] = particle;
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;

			if (_particles == null)
				return;

			for (int i = 0; i < _particles.Length; i++)
			{
				Snowflake particle = _particles[i];
				Color color = Color.FromArgb((int)(particle.Opacity * 255), SnowColor);
				using (SolidBrush brush = new SolidBrush(color))
				{
					graphics.FillEllipse(brush, particle.X, particle.Y, particle.Size, particle.Size);
				}
			}
		}

		public void SetParticleCount(int count)
		{
			ParticleCount = count;
		}
	}
}