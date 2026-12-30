using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace StarterAssets
{
	[RequireComponent(typeof(CharacterController))]
#if ENABLE_INPUT_SYSTEM
	[RequireComponent(typeof(PlayerInput))]
#endif
	public class FirstPersonController : MonoBehaviour
	{
		[Header("Player")]
		[Tooltip("Move speed of the character in m/s")]
		public float MoveSpeed = 5.7f;
		[Tooltip("Stealth walk speed in m/s when holding Shift (silent footsteps)")]
		public float StealthWalkSpeed = 3.0f;
		[Tooltip("Sprint speed of the character in m/s")]
		public float SprintSpeed = 6.6f;
		[Tooltip("Crouch speed of the character in m/s")]
		public float CrouchSpeed = 2.25f;

		[Header("Tactical Audio & Stealth")]
		public AudioClip[] FootstepAudioClips;
		public AudioClip LandingAudioClip;
		public AudioClip JumpAudioClip;
		public bool IsStealthWalking { get; private set; }
		[Tooltip("Rotation speed of the character")]
		public float RotationSpeed = 1.0f;
		[Tooltip("Acceleration and deceleration")]
		public float SpeedChangeRate = 10.0f;

		[Space(10)]
		[Tooltip("The height the player can jump")]
		public float JumpHeight = 1.2f;
		[Tooltip("The character uses its own gravity value. The engine default is -9.81f")]
		public float Gravity = -15.0f;

		[Space(10)]
		[Tooltip("Time required to pass before being able to jump again. Set to 0f to instantly jump again")]
		public float JumpTimeout = 0.1f;
		[Tooltip("Time required to pass before entering the fall state. Useful for walking down stairs")]
		public float FallTimeout = 0.15f;

		[Header("Player Grounded")]
		[Tooltip("If the character is grounded or not. Not part of the CharacterController built in grounded check")]
		public bool Grounded = true;
		[Tooltip("Useful for rough ground")]
		public float GroundedOffset = -0.14f;
		[Tooltip("The radius of the grounded check. Should match the radius of the CharacterController")]
		public float GroundedRadius = 0.5f;
		[Tooltip("What layers the character uses as ground")]
		public LayerMask GroundLayers;

		[Header("Cinemachine & Camera")]
		[Tooltip("The follow target set in the Cinemachine Virtual Camera that the camera will follow")]
		public GameObject CinemachineCameraTarget;
		[Tooltip("How far in degrees can you move the camera up")]
		public float TopClamp = 90.0f;
		[Tooltip("How far in degrees can you move the camera down")]
		public float BottomClamp = -65.0f;
		public float StandingCameraY = 1.62f;
		public float CrouchingCameraY = 1.10f;
		public float CameraForwardOffset = 0.26f;

		[Header("Crouch Settings")]
		public float StandingHeight = 2.0f;
		public float CrouchingHeight = 1.3f;

		[Header("First Person Mesh & Animations")]
		[Tooltip("Drives humanoid animations like strafe, run, crouch, jump on the character's Animator")]
		public bool AnimateCharacter = true;
		[Tooltip("Hide head meshes from the local camera using ShadowsOnly to prevent camera obstruction while casting shadows")]
		public bool HideHeadLocally = true;

		// cinemachine
		private float _cinemachineTargetPitch;

		// player
		private float _speed;
		private float _rotationVelocity;
		private float _verticalVelocity;
		private float _terminalVelocity = 53.0f;
		private bool _isCrouched;
		public bool IsCrouched => _isCrouched;

		// timeout deltatime
		private float _jumpTimeoutDelta;
		private float _fallTimeoutDelta;

		// animation IDs
		private int _animIDMoveX;
		private int _animIDMoveZ;
		private int _animIDSpeed;
		private int _animIDGrounded;
		private int _animIDCrouched;
		private int _animIDJump;

		private Animator _animator;
		private bool _hasAnimator;

#if ENABLE_INPUT_SYSTEM
		private PlayerInput _playerInput;
#endif
		private CharacterController _controller;
		private StarterAssetsInputs _input;
		private WeaponManager _weaponManager;
		private GameObject _mainCamera;
		private bool _isDead;
		private float _deathElapsed;
		private Transform _camDefaultParent;
		private Vector3 _camDefaultLocalPos;
		private Quaternion _camDefaultLocalRot;
		private bool _camMountSaved;
		private float _specYaw;
		private float _specPitch = 16f;
		private readonly System.Collections.Generic.List<ICombatant> _specCandidates = new System.Collections.Generic.List<ICombatant>();
		private int _specIndex = 0;

		private AudioSource _fxAudioSource;
		private float _footstepDist;
		private int _stepClipIndex;
		private bool _isOnLadder;
		private float _ladderDetachCooldown;
		private float _ladderClimbDist;
		private readonly Collider[] _stairHeadroomHits = new Collider[12];
		private bool _wasGrounded = true;
		private float _airborneElapsed;

		public bool IsSpectating { get; private set; }
		public ICombatant SpectatingTarget { get; private set; }

		private const float _threshold = 0.01f;

		private bool IsCurrentDeviceMouse
		{
			get
			{
				#if ENABLE_INPUT_SYSTEM
				return _playerInput != null && _playerInput.currentControlScheme == "KeyboardMouse";
				#else
				return false;
				#endif
			}
		}

		private void Awake()
		{
			MoveSpeed = Mathf.Max(MoveSpeed, 5.7f);
			StealthWalkSpeed = Mathf.Max(StealthWalkSpeed, 3.0f);
			SprintSpeed = Mathf.Max(SprintSpeed, 6.6f);
			CrouchSpeed = Mathf.Max(CrouchSpeed, 2.25f);
			if (_mainCamera == null)
			{
				_mainCamera = GameObject.FindGameObjectWithTag("MainCamera");
			}
			SaveCameraDefaultMount();
		}

		private void SaveCameraDefaultMount()
		{
			if (_camMountSaved || _mainCamera == null) return;
			_camDefaultParent = _mainCamera.transform.parent;
			_camDefaultLocalPos = _mainCamera.transform.localPosition;
			_camDefaultLocalRot = _mainCamera.transform.localRotation;
			_camMountSaved = true;
		}

		private Transform[] _hiddenFirstPersonBones;
		private Transform _hipsBone;
		private Vector3 _defaultHipsLocalPos;
		private Transform _terroristRoot;
		private Transform _ctRoot;
		private Vector3 _defaultTerroristHipsPos;
		private Vector3 _defaultCtHipsPos;

		private void Start()
		{
			_controller = GetComponent<CharacterController>();
			if (_controller != null)
			{
				if (_controller.radius < 0.42f) _controller.radius = 0.42f;
				_controller.slopeLimit = Mathf.Max(_controller.slopeLimit, 58f);
				_controller.stepOffset = Mathf.Clamp(Mathf.Max(_controller.stepOffset, 0.56f), 0.1f, _controller.height * 0.45f);
			}
			_input = GetComponent<StarterAssetsInputs>();
			_weaponManager = GetComponent<WeaponManager>();
			_fxAudioSource = gameObject.AddComponent<AudioSource>();
			_fxAudioSource.playOnAwake = false;
			_fxAudioSource.spatialBlend = 0f;
			_wasGrounded = Grounded;
#if ENABLE_INPUT_SYSTEM
			_playerInput = GetComponent<PlayerInput>();
#else
			Debug.LogError("Starter Assets package is missing dependencies. Please use Tools/Starter Assets/Reinstall Dependencies to fix it");
#endif

			_terroristRoot = transform.Find("SOLDADO OBJ TEXTURAS");
			if (_terroristRoot == null)
			{
				foreach (var anim in GetComponentsInChildren<Animator>(true))
				{
					if (anim.gameObject.name.ToLower().Contains("soldado"))
					{
						_terroristRoot = anim.transform;
						break;
					}
				}
			}
			_ctRoot = transform.Find("SWAT_Character");
			if (_terroristRoot != null)
			{
				var h = _terroristRoot.Find("mixamorig:Hips");
				if (h != null) _defaultTerroristHipsPos = h.localPosition;
			}
			if (_ctRoot != null)
			{
				var h = _ctRoot.Find("swat:Hips");
				if (h != null) _defaultCtHipsPos = h.localPosition;
			}

			AssignAnimationIDs();
			OnTeamChanged(_weaponManager != null ? _weaponManager.playerTeam : PlayerTeam.Terrorist);

			// reset our timeouts on start
			_jumpTimeoutDelta = JumpTimeout;
			_fallTimeoutDelta = FallTimeout;
		}

		public void OnTeamChanged(PlayerTeam team)
		{
			bool useCT = (team == PlayerTeam.CounterTerrorist && _ctRoot != null);
			if (_terroristRoot != null) _terroristRoot.gameObject.SetActive(!useCT);
			if (_ctRoot != null) _ctRoot.gameObject.SetActive(useCT);

			Transform activeRoot = useCT ? _ctRoot : _terroristRoot;
			if (activeRoot != null)
			{
				activeRoot.localPosition = Vector3.zero;
				activeRoot.localRotation = Quaternion.identity;
				_animator = activeRoot.GetComponent<Animator>();
				_hasAnimator = _animator != null;
				if (_hasAnimator) _animator.applyRootMotion = false;

				bool isSwat = activeRoot.Find("swat:Hips") != null;
				_hipsBone = activeRoot.Find(isSwat ? "swat:Hips" : "mixamorig:Hips");
				_defaultHipsLocalPos = isSwat ? _defaultCtHipsPos : _defaultTerroristHipsPos;
			}
			else
			{
				_animator = null;
				_hasAnimator = false;
				_hipsBone = null;
			}

			CacheHiddenFirstPersonBones();
			SetupLocalVisibility();
		}

		private void CacheHiddenFirstPersonBones()
		{
			if (_animator == null)
			{
				_hiddenFirstPersonBones = System.Array.Empty<Transform>();
				return;
			}
			// Solo ocultamos cuello y cabeza para usar los brazos reales del personaje con el arma
			string prefix = _animator.transform.Find("swat:Hips") != null ? "swat:" : "mixamorig:";
			string[] hideBoneNames = { prefix + "Neck", prefix + "Neck1", prefix + "Head" };
			var found = new System.Collections.Generic.List<Transform>(hideBoneNames.Length);
			foreach (var t in _animator.GetComponentsInChildren<Transform>(true))
			{
				for (int i = 0; i < hideBoneNames.Length; i++)
				{
					if (t.name == hideBoneNames[i])
					{
						found.Add(t);
						break;
					}
				}
			}
			_hiddenFirstPersonBones = found.ToArray();
		}

		private void AssignAnimationIDs()
		{
			_animIDMoveX = Animator.StringToHash("MoveX");
			_animIDMoveZ = Animator.StringToHash("MoveZ");
			_animIDSpeed = Animator.StringToHash("Speed");
			_animIDGrounded = Animator.StringToHash("IsGrounded");
			_animIDCrouched = Animator.StringToHash("IsCrouched");
			_animIDJump = Animator.StringToHash("Jump");
		}

		private void SetupLocalVisibility()
		{
			// Asegurar que el Animator evalúe sus transformaciones en AnimatePhysics o Normal,
			// pero para permitir manipulación manual limpia en LateUpdate aseguramos cullingMode
			if (_animator != null)
			{
				_animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
			}

			if (!HideHeadLocally) return;

			// Solo aplicamos visibilidad local a las mallas del cuerpo del jugador (SOLDADO / SWAT),
			// sin tocar nunca las mallas propias del viewmodel de armas (Hand_Mesh, etc.).
			ApplyLocalVisibilityToBodyRoot(_terroristRoot);
			ApplyLocalVisibilityToBodyRoot(_ctRoot);
		}

		private static void ApplyLocalVisibilityToBodyRoot(Transform root)
		{
			if (root == null) return;
			foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
			{
				string rName = smr.name.ToLower();
				if (rName.Contains("mask") || rName.Contains("eye") || rName.Contains("eyelash") || rName.Contains("head"))
				{
					smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
				}
				else
				{
					smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
					smr.updateWhenOffscreen = true;
					smr.enabled = true;
				}
			}
		}

		private void Update()
		{
			if (WeaponManager.IsGameMenuBlockingInput)
			{
				if (_input != null)
				{
					_input.move = Vector2.zero;
					_input.jump = false;
					_input.sprint = false;
				}
				if (_hasAnimator && _animator != null)
				{
					_animator.SetFloat(_animIDSpeed, 0f, 0.1f, Time.deltaTime);
					_animator.SetFloat(_animIDMoveX, 0f, 0.1f, Time.deltaTime);
					_animator.SetFloat(_animIDMoveZ, 0f, 0.1f, Time.deltaTime);
				}
				return;
			}
			if (_isDead || (_weaponManager != null && _weaponManager.IsDead))
			{
				UpdateDeathCollapse();
				return;
			}
			bool buyFrozen = MatchRoundManager.Instance != null && MatchRoundManager.Instance.IsBuyFreezeActive;
			if (buyFrozen && _input != null)
			{
				_input.move = Vector2.zero;
				_input.jump = false;
			}
			HandleCrouch();
			if (TryHandleLadderClimb(buyFrozen))
			{
				return;
			}
			GroundedCheck();
			TrackLandingAudio();
			JumpAndGravity();
			Move();
		}

		private void LateUpdate()
		{
			if (IsSpectating)
			{
				if (!WeaponManager.IsGameMenuBlockingInput)
				{
					UpdateSpectatorCamera();
				}
				return;
			}
			if (!WeaponManager.IsGameMenuBlockingInput && !_isDead && (_weaponManager == null || !_weaponManager.IsDead))
			{
				CameraRotation();
			}
			UpdateBodyMeshFirstPersonBones();
		}

		public void OnPlayerDied()
		{
			_isDead = true;
			_isOnLadder = false;
			_ladderDetachCooldown = 0f;
			_ladderClimbDist = 0f;
			IsSpectating = false;
			SpectatingTarget = null;
			_deathElapsed = 0f;
			_speed = 0f;
			_verticalVelocity = 0f;
			_footstepDist = 0f;
			_wasGrounded = true;
			_airborneElapsed = 0f;
			_isCrouched = false;
			if (_input != null)
			{
				_input.move = Vector2.zero;
				_input.look = Vector2.zero;
				_input.jump = false;
				_input.sprint = false;
			}
			if (_hasAnimator)
			{
				_animator.SetFloat(_animIDSpeed, 0f);
				_animator.SetFloat(_animIDMoveX, 0f);
				_animator.SetFloat(_animIDMoveZ, 0f);
			}
			SetBodyShadowCastingOnly(_terroristRoot);
			SetBodyShadowCastingOnly(_ctRoot);
		}

		private static void SetBodyShadowCastingOnly(Transform root)
		{
			if (root == null) return;
			foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
			{
				smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
			}
		}

		public void OnPlayerRespawned(Vector3 spawnPos, Quaternion spawnRot)
		{
			_isDead = false;
			IsSpectating = false;
			SpectatingTarget = null;
			_deathElapsed = 0f;
			RestoreFirstPersonCameraMount();
			_speed = 0f;
			_verticalVelocity = 0f;
			_footstepDist = 0f;
			_wasGrounded = true;
			_airborneElapsed = 0f;
			_isCrouched = false;
			if (_controller != null)
			{
				_controller.enabled = false;
				_controller.height = StandingHeight;
				_controller.center = new Vector3(0f, StandingHeight * 0.465f, 0f);
				transform.SetPositionAndRotation(spawnPos, spawnRot);
				_controller.enabled = true;
			}
			else
			{
				transform.SetPositionAndRotation(spawnPos, spawnRot);
			}

			_cinemachineTargetPitch = 0f;
			SetupLocalVisibility();
			if (CinemachineCameraTarget != null)
			{
				CinemachineCameraTarget.transform.localPosition = new Vector3(0f, StandingCameraY, CameraForwardOffset);
				CinemachineCameraTarget.transform.localRotation = Quaternion.identity;
			}
		}

		private void UpdateDeathCollapse()
		{
			_deathElapsed += Time.deltaTime;
			GroundedCheck();
			if (Grounded && _verticalVelocity < 0f) _verticalVelocity = -2f;
			else _verticalVelocity += Gravity * Time.deltaTime;

			if (_controller != null && _controller.enabled)
			{
				_controller.height = Mathf.Lerp(_controller.height, 0.55f, Time.deltaTime * 10f);
				_controller.center = new Vector3(0f, _controller.height * 0.5f, 0f);
				_controller.Move(new Vector3(0f, _verticalVelocity, 0f) * Time.deltaTime);
			}

			if (CinemachineCameraTarget != null && !IsSpectating)
			{
				float t = Mathf.Clamp01(_deathElapsed / 0.45f);
				float smooth = t * t * (3f - 2f * t);
				Vector3 camPos = CinemachineCameraTarget.transform.localPosition;
				camPos.y = Mathf.Lerp(camPos.y, 0.22f, Time.deltaTime * 10f);
				camPos.z = Mathf.Lerp(camPos.z, 0.45f, Time.deltaTime * 10f);
				CinemachineCameraTarget.transform.localPosition = camPos;

				Quaternion fallenRot = Quaternion.Euler(18f, 0f, -68f);
				CinemachineCameraTarget.transform.localRotation = Quaternion.Slerp(
					Quaternion.Euler(_cinemachineTargetPitch, 0f, 0f),
					fallenRot,
					smooth);
			}

			if (_deathElapsed >= 1.35f)
			{
				if (!IsSpectating)
				{
					AcquireSpectatorTarget(0);
					if (SpectatingTarget != null)
					{
						EnterSpectatorMode();
					}
				}
				else
				{
					HandleSpectatorCycleInput();
				}
			}
		}

		private void EnterSpectatorMode()
		{
			SaveCameraDefaultMount();
			IsSpectating = true;
			if (_mainCamera != null)
			{
				var brain = _mainCamera.GetComponent("CinemachineBrain") as Behaviour;
				if (brain != null) brain.enabled = false;
				_mainCamera.transform.SetParent(null, true);
				Camera cam = _mainCamera.GetComponent<Camera>();
				if (cam != null) cam.fieldOfView = 74f;
			}
			if (SpectatingTarget != null && SpectatingTarget.Transform != null)
			{
				_specYaw = SpectatingTarget.Transform.eulerAngles.y;
			}
			_specPitch = 16f;
		}

		private void RestoreFirstPersonCameraMount()
		{
			if (_mainCamera == null || !_camMountSaved) return;
			_mainCamera.transform.SetParent(_camDefaultParent, false);
			_mainCamera.transform.localPosition = _camDefaultLocalPos;
			_mainCamera.transform.localRotation = _camDefaultLocalRot;
			var brain = _mainCamera.GetComponent("CinemachineBrain") as Behaviour;
			if (brain != null) brain.enabled = true;
		}

		private void HandleSpectatorCycleInput()
		{
			int delta = 0;
#if ENABLE_INPUT_SYSTEM
			if (Mouse.current != null)
			{
				if (Mouse.current.leftButton.wasPressedThisFrame) delta = 1;
				else if (Mouse.current.rightButton.wasPressedThisFrame) delta = -1;
			}
			if (delta == 0 && Keyboard.current != null)
			{
				if (Keyboard.current.rightArrowKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.eKey.wasPressedThisFrame)
					delta = 1;
				else if (Keyboard.current.leftArrowKey.wasPressedThisFrame || Keyboard.current.qKey.wasPressedThisFrame)
					delta = -1;
			}
#else
			if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.E))
				delta = 1;
			else if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.Q))
				delta = -1;
#endif
			if (delta != 0)
			{
				CycleSpectatorTarget(delta);
			}
		}

		public void CycleSpectatorTarget(int delta)
		{
			AcquireSpectatorTarget(delta);
		}

		private void AcquireSpectatorTarget(int delta)
		{
			_specCandidates.Clear();
			var mgr = MatchRoundManager.Instance;
			if (mgr != null)
			{
				PlayerTeam preferred = _weaponManager != null ? _weaponManager.playerTeam : PlayerTeam.Terrorist;
				for (int pass = 0; pass < 2; pass++)
				{
					bool onlyPreferredTeam = (pass == 0);
					for (int i = 0; i < mgr.Combatants.Count; i++)
					{
						var b = mgr.Combatants[i];
						if (b == null || !b.IsAlive || b == (ICombatant)_weaponManager) continue;
						if (onlyPreferredTeam && b.Team != preferred) continue;
						if (!_specCandidates.Contains(b)) _specCandidates.Add(b);
					}
					if (_specCandidates.Count > 0) break;
				}
			}

			if (_specCandidates.Count == 0)
			{
				SpectatingTarget = null;
				return;
			}

			int curIdx = SpectatingTarget != null ? _specCandidates.IndexOf(SpectatingTarget) : -1;
			if (curIdx < 0)
			{
				_specIndex = 0;
			}
			else
			{
				_specIndex = (curIdx + delta + _specCandidates.Count * 4) % _specCandidates.Count;
			}
			SpectatingTarget = _specCandidates[_specIndex];
			if (SpectatingTarget != null && SpectatingTarget.Transform != null && delta != 0)
			{
				_specYaw = SpectatingTarget.Transform.eulerAngles.y;
			}
		}

		private void UpdateSpectatorCamera()
		{
			if (_mainCamera == null) return;
			if (SpectatingTarget == null || !SpectatingTarget.IsAlive || SpectatingTarget.Transform == null)
			{
				AcquireSpectatorTarget(1);
				if (SpectatingTarget == null || SpectatingTarget.Transform == null) return;
				_specYaw = SpectatingTarget.Transform.eulerAngles.y;
			}

			if (_input != null && _input.look.sqrMagnitude >= _threshold)
			{
				float mult = IsCurrentDeviceMouse ? 1.0f : Time.deltaTime;
				_specYaw += _input.look.x * RotationSpeed * mult;
				_specPitch = ClampAngle(_specPitch + _input.look.y * RotationSpeed * mult, -15f, 65f);
			}
			else
			{
				// Seguimiento suave detrás del objetivo cuando no se mueve el ratón
				float targetYaw = SpectatingTarget.Transform.eulerAngles.y;
				_specYaw = Mathf.LerpAngle(_specYaw, targetYaw, Time.deltaTime * 2.5f);
			}

			Vector3 pivot = SpectatingTarget.Transform.position + Vector3.up * 1.48f;
			Quaternion orbitRot = Quaternion.Euler(_specPitch, _specYaw, 0f);
			Vector3 backDir = orbitRot * Vector3.back;
			float desiredDist = 2.85f;
			float safeDist = ComputeSafeSpectatorDistance(pivot, backDir, desiredDist, SpectatingTarget.Transform);

			Vector3 desiredCamPos = pivot + backDir * safeDist;
			_mainCamera.transform.position = Vector3.Lerp(_mainCamera.transform.position, desiredCamPos, Time.deltaTime * 18f);
			_mainCamera.transform.LookAt(pivot + Vector3.up * 0.10f);
		}

		private float ComputeSafeSpectatorDistance(Vector3 pivot, Vector3 dir, float maxDist, Transform ignoreTarget)
		{
			float closest = maxDist;
			var hits = Physics.RaycastAll(pivot, dir, maxDist, ~0, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < hits.Length; i++)
			{
				Transform hT = hits[i].collider.transform;
				if (hT == transform || hT.IsChildOf(transform)) continue;
				if (ignoreTarget != null && (hT == ignoreTarget || hT.IsChildOf(ignoreTarget))) continue;
				float d = Mathf.Max(0.45f, hits[i].distance - 0.22f);
				if (d < closest) closest = d;
			}
			return closest;
		}

		private void UpdateBodyMeshFirstPersonBones()
		{
			// En primera persona ocultamos cuello, cabeza y brazos del modelo 3ra persona para que no tapen la cámara ni floten.
			if (_hiddenFirstPersonBones != null)
			{
				for (int i = 0; i < _hiddenFirstPersonBones.Length; i++)
				{
					if (_hiddenFirstPersonBones[i] != null)
					{
						_hiddenFirstPersonBones[i].localScale = Vector3.zero;
					}
				}
			}

			// Fijamos solo la traslación horizontal (X y Z) de la cadera para eliminar el desplazamiento lateral de ~34cm al caminar,
			// SIN tocar ninguna rotación de cadera ni columna para que las piernas y los pies nunca se tuerzan.
			if (_hipsBone != null)
			{
				Vector3 hPos = _hipsBone.localPosition;
				hPos.x = _defaultHipsLocalPos.x;
				hPos.z = _defaultHipsLocalPos.z;
				_hipsBone.localPosition = hPos;
			}
		}

		private void HandleCrouch()
		{
			_isCrouched = KerekeInput.IsHeld(GameAction.Crouch);

			// Adjust collider height smoothly
			float targetHeight = _isCrouched ? CrouchingHeight : StandingHeight;
			float targetCenterY = targetHeight * 0.465f; // keep feet at ground level
			_controller.height = Mathf.Lerp(_controller.height, targetHeight, Time.deltaTime * 12f);
			_controller.center = new Vector3(0f, Mathf.Lerp(_controller.center.y, targetCenterY, Time.deltaTime * 12f), 0f);
			_controller.stepOffset = Mathf.Clamp(0.56f, 0.1f, _controller.height * 0.45f);

			// Adjust camera height and forward offset smoothly to keep eyes naturally aligned with body
			// y despejar los brazos cuando el jugador apunta hacia arriba
			if (CinemachineCameraTarget != null)
			{
				float camPitch = CinemachineCameraTarget.transform.localEulerAngles.x;
				if (camPitch > 180f) camPitch -= 360f;
				float lookUpFactor = Mathf.Clamp01((-camPitch - 8f) / 57f);

				float baseCamY = _isCrouched ? Mathf.Max(CrouchingCameraY, 1.15f) : StandingCameraY;
				float baseCamZ = _isCrouched ? (CameraForwardOffset + 0.08f) : CameraForwardOffset;
				float targetCamY = baseCamY + 0.08f * lookUpFactor;
				float targetCamZ = Mathf.Lerp(baseCamZ, 0.04f, lookUpFactor);

				Vector3 camPos = CinemachineCameraTarget.transform.localPosition;
				camPos.y = Mathf.Lerp(camPos.y, targetCamY, Time.deltaTime * 16f);
				camPos.z = Mathf.Lerp(camPos.z, targetCamZ, Time.deltaTime * 16f);
				CinemachineCameraTarget.transform.localPosition = camPos;
			}
		}

		private void GroundedCheck()
		{
			// Evaluamos contacto con el suelo combinando el chequeo físico de esfera y el estado del CharacterController
			Vector3 spherePosition = new Vector3(transform.position.x, transform.position.y - GroundedOffset, transform.position.z);
			bool sphereHit = Physics.CheckSphere(spherePosition, GroundedRadius, GroundLayers, QueryTriggerInteraction.Ignore);
			Grounded = sphereHit || (_controller != null && _controller.isGrounded);
		}

		public void AddRecoil(float pitchKick)
		{
			_cinemachineTargetPitch -= pitchKick;
			_cinemachineTargetPitch = ClampAngle(_cinemachineTargetPitch, BottomClamp, TopClamp);
			if (CinemachineCameraTarget != null)
			{
				CinemachineCameraTarget.transform.localRotation = Quaternion.Euler(_cinemachineTargetPitch, 0.0f, 0.0f);
			}
		}

		private void CameraRotation()
		{
			// if there is an input
			if (_input != null && _input.look.sqrMagnitude >= _threshold)
			{
				// Don't multiply mouse input by Time.deltaTime
				float deltaTimeMultiplier = IsCurrentDeviceMouse ? 1.0f : Time.deltaTime;
				
				_cinemachineTargetPitch += _input.look.y * RotationSpeed * deltaTimeMultiplier;
				_rotationVelocity = _input.look.x * RotationSpeed * deltaTimeMultiplier;

				// clamp our pitch rotation
				_cinemachineTargetPitch = ClampAngle(_cinemachineTargetPitch, BottomClamp, TopClamp);

				// Update Cinemachine camera target pitch
				if (CinemachineCameraTarget != null)
				{
					CinemachineCameraTarget.transform.localRotation = Quaternion.Euler(_cinemachineTargetPitch, 0.0f, 0.0f);
				}

				// rotate the player left and right
				transform.Rotate(Vector3.up * _rotationVelocity);
			}
		}

		private void TrackLandingAudio()
		{
			if (!Grounded)
			{
				_airborneElapsed += Time.deltaTime;
			}
			else
			{
				if (!_wasGrounded && _airborneElapsed > 0.14f)
				{
					PlayLocalStepClip(LandingAudioClip != null ? LandingAudioClip : TacticalCombatFX.GetFallbackLandClip(), 0.52f * TacticalAudioSettings.StepsVolume, Random.Range(0.95f, 1.05f));
					if (_weaponManager != null)
					{
						MatchRoundManager.Instance?.BroadcastNoise(transform.position, 14.5f, _weaponManager.playerTeam, _weaponManager);
					}
				}
				_airborneElapsed = 0f;
			}
			_wasGrounded = Grounded;
		}

		private void PlayLocalStepClip(AudioClip clip, float volume, float pitch)
		{
			if (clip == null || _fxAudioSource == null || volume <= 0.001f) return;
			_fxAudioSource.pitch = pitch;
			_fxAudioSource.PlayOneShot(clip, volume);
		}

		private AudioClip PickFootstepClip()
		{
			if (FootstepAudioClips != null && FootstepAudioClips.Length > 0)
			{
				int idx = Random.Range(0, FootstepAudioClips.Length);
				if (FootstepAudioClips[idx] != null) return FootstepAudioClips[idx];
			}
			return TacticalCombatFX.GetFallbackFootstepClip(_stepClipIndex++);
		}

		private void Move()
		{
			bool buyFrozen = MatchRoundManager.Instance != null && MatchRoundManager.Instance.IsBuyFreezeActive;
			bool plantFrozen = _weaponManager != null && _weaponManager.IsPlanting;
			bool movementLocked = buyFrozen || plantFrozen;
			bool shiftHeld = !movementLocked && KerekeInput.IsHeld(GameAction.Stealth);

			Vector2 rawMove = movementLocked ? Vector2.zero : KerekeInput.GetMoveVector();
			if (!movementLocked && rawMove == Vector2.zero && _input != null && _input.analogMovement)
			{
				rawMove = _input.move;
			}
			bool hasMoveInput = rawMove != Vector2.zero;
			IsStealthWalking = !_isCrouched && shiftHeld && hasMoveInput;

			// Desplazamiento táctico estilo CS: correr normal hace ruido; Shift o agachado es sigilo silencioso
			float targetSpeed = MoveSpeed;
			if (_isCrouched)
			{
				targetSpeed = CrouchSpeed;
			}
			else if (shiftHeld)
			{
				targetSpeed = StealthWalkSpeed;
			}

			if (!hasMoveInput) targetSpeed = 0.0f;

			// a reference to the players current horizontal velocity
			float currentHorizontalSpeed = new Vector3(_controller.velocity.x, 0.0f, _controller.velocity.z).magnitude;

			float speedOffset = 0.1f;
			float inputMagnitude = (_input != null && _input.analogMovement) ? _input.move.magnitude : 1f;

			// accelerate or decelerate to target speed
			if (currentHorizontalSpeed < targetSpeed - speedOffset || currentHorizontalSpeed > targetSpeed + speedOffset)
			{
				_speed = Mathf.Lerp(currentHorizontalSpeed, targetSpeed * inputMagnitude, Time.deltaTime * SpeedChangeRate);
				_speed = Mathf.Round(_speed * 1000f) / 1000f;
			}
			else
			{
				_speed = targetSpeed;
			}

			// normalise input direction
			Vector2 moveInput = rawMove;
			Vector3 inputDirection = new Vector3(moveInput.x, 0.0f, moveInput.y).normalized;

			if (moveInput != Vector2.zero)
			{
				inputDirection = transform.right * moveInput.x + transform.forward * moveInput.y;
			}

			// move the player
			Vector3 preMovePos = transform.position;
			Vector3 horizStep = inputDirection.normalized * (_speed * Time.deltaTime);
			_controller.Move(horizStep + new Vector3(0.0f, _verticalVelocity, 0.0f) * Time.deltaTime);
			if (Grounded && hasMoveInput && !_isOnLadder)
			{
				TryStepUpStairs(inputDirection, horizStep.magnitude, preMovePos);
			}

			// Pasos tácticos solo al correr en pie y sin sigilo (Shift)
			if (Grounded && !_isCrouched && !shiftHeld && hasMoveInput && currentHorizontalSpeed > 3.1f)
			{
				_footstepDist += currentHorizontalSpeed * Time.deltaTime;
				if (_footstepDist >= 2.0f)
				{
					_footstepDist = 0f;
					PlayLocalStepClip(PickFootstepClip(), 0.42f * TacticalAudioSettings.StepsVolume, Random.Range(0.93f, 1.07f));
					if (_weaponManager != null)
					{
						MatchRoundManager.Instance?.BroadcastNoise(transform.position, 16.5f, _weaponManager.playerTeam, _weaponManager);
					}
				}
			}
			else
			{
				_footstepDist = 0f;
			}

			// Update humanoid animations on the character
			if (_hasAnimator && AnimateCharacter)
			{
				_animator.SetFloat(_animIDMoveX, moveInput.x, 0.12f, Time.deltaTime);
				_animator.SetFloat(_animIDMoveZ, moveInput.y, 0.1f, Time.deltaTime);
				_animator.SetFloat(_animIDSpeed, _speed, 0.1f, Time.deltaTime);
				_animator.SetBool(_animIDGrounded, Grounded);
				_animator.SetBool(_animIDCrouched, _isCrouched);
			}
		}

		private bool TryHandleLadderClimb(bool buyFrozen)
		{
			if (_controller == null || buyFrozen || (_weaponManager != null && _weaponManager.IsPlanting))
			{
				_isOnLadder = false;
				return false;
			}
			if (Time.time < _ladderDetachCooldown)
			{
				_isOnLadder = false;
				return false;
			}

			TacticalLadder ladder = TacticalLadder.FindOverlapping(transform.position, _controller.radius + 0.08f, _controller.height);
			if (ladder == null)
			{
				_isOnLadder = false;
				return false;
			}

			Vector2 rawMove = KerekeInput.GetMoveVector();
			if (!_isOnLadder)
			{
				// Enganchar al caminar hacia la escalera o al estar en el aire tocándola
				if (rawMove.y <= 0.15f && Grounded) return false;
				_isOnLadder = true;
				_verticalVelocity = 0f;
			}

			if (KerekeInput.WasPressedThisFrame(GameAction.Jump))
			{
				_isOnLadder = false;
				_ladderDetachCooldown = Time.time + 0.30f;
				_verticalVelocity = 4.5f;
				_controller.Move(-transform.forward * 0.18f + Vector3.up * 0.06f);
				return false;
			}

			float climbDir = rawMove.y;
			if (climbDir > 0.1f && _cinemachineTargetPitch > 30f)
			{
				climbDir = -1f;
			}

			float climbSpeed = (_isCrouched || KerekeInput.IsHeld(GameAction.Stealth)) ? 2.4f : 4.4f;
			Vector3 climbDelta = Vector3.up * (climbDir * climbSpeed * Time.deltaTime);
			Vector3 strafeDelta = transform.right * (rawMove.x * 2.4f * Time.deltaTime);

			Bounds lb = ladder.WorldBounds;
			Vector3 pullXZ = new Vector3(lb.center.x - transform.position.x, 0f, lb.center.z - transform.position.z);
			if (pullXZ.sqrMagnitude > 0.36f) pullXZ = pullXZ.normalized * 0.6f;

			Vector3 topAssist = Vector3.zero;
			if (climbDir > 0.1f && transform.position.y >= lb.max.y - 0.35f)
			{
				topAssist = transform.forward * (3.8f * Time.deltaTime) + Vector3.up * (1.8f * Time.deltaTime);
			}

			_controller.Move(climbDelta + strafeDelta + pullXZ * (Time.deltaTime * 2.5f) + topAssist);

			Grounded = true;
			_verticalVelocity = 0f;
			_fallTimeoutDelta = FallTimeout;
			_wasGrounded = true;
			_airborneElapsed = 0f;

			float stepTravel = Mathf.Abs(climbDelta.y) + strafeDelta.magnitude;
			if (stepTravel > 0.001f && !KerekeInput.IsHeld(GameAction.Stealth) && !_isCrouched)
			{
				_ladderClimbDist += stepTravel;
				if (_ladderClimbDist >= 0.95f)
				{
					_ladderClimbDist = 0f;
					PlayLocalStepClip(PickFootstepClip(), 0.38f * TacticalAudioSettings.StepsVolume, Random.Range(0.95f, 1.08f));
				}
			}

			if (climbDir > 0.1f && transform.position.y > lb.max.y + 0.05f)
			{
				_isOnLadder = false;
				_ladderDetachCooldown = Time.time + 0.22f;
			}
			else if (climbDir < -0.1f && _controller.isGrounded && transform.position.y <= lb.min.y + 0.28f)
			{
				_isOnLadder = false;
			}

			if (_hasAnimator && AnimateCharacter)
			{
				_animator.SetFloat(_animIDMoveX, rawMove.x, 0.1f, Time.deltaTime);
				_animator.SetFloat(_animIDMoveZ, climbDir, 0.1f, Time.deltaTime);
				_animator.SetFloat(_animIDSpeed, Mathf.Abs(climbDir) * climbSpeed, 0.1f, Time.deltaTime);
				_animator.SetBool(_animIDGrounded, true);
				_animator.SetBool(_animIDCrouched, _isCrouched);
			}
			return true;
		}

		private void TryStepUpStairs(Vector3 moveDir, float desiredDist, Vector3 preMovePos)
		{
			if (desiredDist < 0.002f) return;
			float actualHoriz = new Vector2(transform.position.x - preMovePos.x, transform.position.z - preMovePos.z).magnitude;
			if (actualHoriz >= desiredDist * 0.48f) return;

			Vector3 flatDir = new Vector3(moveDir.x, 0f, moveDir.z);
			if (flatDir.sqrMagnitude < 1e-4f) return;
			flatDir.Normalize();

			float probeDist = _controller.radius + 0.18f;
			Vector3 rayStart = preMovePos + Vector3.up * 0.62f + flatDir * probeDist;
			RaycastHit[] hits = Physics.RaycastAll(rayStart, Vector3.down, 0.58f, ~0, QueryTriggerInteraction.Ignore);
			float bestY = float.MinValue;
			RaycastHit bestHit = default;
			bool found = false;
			for (int i = 0; i < hits.Length; i++)
			{
				var c = hits[i].collider;
				if (c == null || c.transform.IsChildOf(transform)) continue;
				if (c.GetComponentInParent<BotAgent>() != null || c.GetComponentInParent<NetworkPlayerAvatar>() != null) continue;
				if (hits[i].normal.y < 0.62f) continue;
				float dy = hits[i].point.y - preMovePos.y;
				if (dy <= 0.05f || dy > 0.58f) continue;
				if (hits[i].point.y > bestY)
				{
					bestY = hits[i].point.y;
					bestHit = hits[i];
					found = true;
				}
			}
			if (!found) return;

			float stepLift = bestHit.point.y - transform.position.y;
			if (stepLift <= 0.02f || stepLift > 0.60f) return;

			float r = _controller.radius * 0.85f;
			Vector3 capBot = new Vector3(bestHit.point.x, bestHit.point.y + r + 0.08f, bestHit.point.z);
			Vector3 capTop = new Vector3(bestHit.point.x, bestHit.point.y + _controller.height - r - 0.04f, bestHit.point.z);
			int blockCount = Physics.OverlapCapsuleNonAlloc(capBot, capTop, r, _stairHeadroomHits, ~0, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < blockCount; i++)
			{
				var c = _stairHeadroomHits[i];
				if (c == null || c.transform.IsChildOf(transform)) continue;
				if (c.GetComponentInParent<BotAgent>() != null || c.GetComponentInParent<NetworkPlayerAvatar>() != null) continue;
				return;
			}

			_controller.Move(new Vector3(0f, stepLift + 0.02f, 0f) + flatDir * Mathf.Max(0.02f, desiredDist - actualHoriz));
		}

		private void JumpAndGravity()
		{
			if (Grounded)
			{
				_fallTimeoutDelta = FallTimeout;

				if (_verticalVelocity < 0.0f)
				{
					_verticalVelocity = -2f;
				}

				// Jump
				bool buyFrozen = MatchRoundManager.Instance != null && MatchRoundManager.Instance.IsBuyFreezeActive;
				bool plantFrozen = _weaponManager != null && _weaponManager.IsPlanting;
				if (!buyFrozen && !plantFrozen && KerekeInput.WasPressedThisFrame(GameAction.Jump) && _jumpTimeoutDelta <= 0.0f)
				{
					_verticalVelocity = Mathf.Sqrt(JumpHeight * -2f * Gravity);
					PlayLocalStepClip(JumpAudioClip != null ? JumpAudioClip : TacticalCombatFX.GetFallbackJumpClip(), 0.28f * TacticalAudioSettings.StepsVolume, Random.Range(0.96f, 1.05f));
					if (_weaponManager != null)
					{
						MatchRoundManager.Instance?.BroadcastNoise(transform.position, 10.5f, _weaponManager.playerTeam, _weaponManager);
					}

					if (_hasAnimator && AnimateCharacter)
					{
						_animator.SetTrigger(_animIDJump);
					}
				}

				if (_jumpTimeoutDelta >= 0.0f)
				{
					_jumpTimeoutDelta -= Time.deltaTime;
				}
			}
			else
			{
				_jumpTimeoutDelta = JumpTimeout;

				if (_fallTimeoutDelta >= 0.0f)
				{
					_fallTimeoutDelta -= Time.deltaTime;
				}

				if (_input != null) _input.jump = false;
			}

			if (_verticalVelocity < _terminalVelocity)
			{
				_verticalVelocity += Gravity * Time.deltaTime;
			}
		}

		private static float ClampAngle(float lfAngle, float lfMin, float lfMax)
		{
			if (lfAngle < -360f) lfAngle += 360f;
			if (lfAngle > 360f) lfAngle -= 360f;
			return Mathf.Clamp(lfAngle, lfMin, lfMax);
		}

		private void OnDrawGizmosSelected()
		{
			Color transparentGreen = new Color(0.0f, 1.0f, 0.0f, 0.35f);
			Color transparentRed = new Color(1.0f, 0.0f, 0.0f, 0.35f);

			if (Grounded) Gizmos.color = transparentGreen;
			else Gizmos.color = transparentRed;

			Gizmos.DrawSphere(new Vector3(transform.position.x, transform.position.y - GroundedOffset, transform.position.z), GroundedRadius);
		}
	}
}
