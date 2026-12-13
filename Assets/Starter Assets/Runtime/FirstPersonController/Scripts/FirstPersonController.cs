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
		public float MoveSpeed = 4.0f;
		[Tooltip("Sprint speed of the character in m/s")]
		public float SprintSpeed = 6.0f;
		[Tooltip("Crouch speed of the character in m/s")]
		public float CrouchSpeed = 2.0f;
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
			if (_mainCamera == null)
			{
				_mainCamera = GameObject.FindGameObjectWithTag("MainCamera");
			}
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
			_input = GetComponent<StarterAssetsInputs>();
			_weaponManager = GetComponent<WeaponManager>();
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

			// Prevent head/eyes/mask geometry AND base skin Body from obstructing camera while keeping shadow active
			var renderers = GetComponentsInChildren<SkinnedMeshRenderer>(true);
			foreach (var smr in renderers)
			{
				string rName = smr.name.ToLower();
				if (rName.Contains("mask") || rName.Contains("eye") || rName.Contains("eyelash") || rName.Contains("head"))
				{
					smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
				}
				else
				{
					smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
					smr.enabled = true;
				}
			}
		}

		private void Update()
		{
			if (_isDead || (_weaponManager != null && _weaponManager.IsDead))
			{
				UpdateDeathCollapse();
				return;
			}
			HandleCrouch();
			GroundedCheck();
			JumpAndGravity();
			Move();
		}

		private void LateUpdate()
		{
			if (!_isDead && (_weaponManager == null || !_weaponManager.IsDead))
			{
				CameraRotation();
			}
			UpdateBodyMeshFirstPersonBones();
		}

		public void OnPlayerDied()
		{
			_isDead = true;
			_deathElapsed = 0f;
			_speed = 0f;
			_verticalVelocity = 0f;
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
			foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
			{
				smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
			}
		}

		public void OnPlayerRespawned(Vector3 spawnPos, Quaternion spawnRot)
		{
			_isDead = false;
			_deathElapsed = 0f;
			_speed = 0f;
			_verticalVelocity = 0f;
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

			if (CinemachineCameraTarget != null)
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
			bool crouchPressed = false;
#if ENABLE_INPUT_SYSTEM
			if (Keyboard.current != null)
			{
				crouchPressed = Keyboard.current.leftCtrlKey.isPressed || Keyboard.current.cKey.isPressed;
			}
#else
			crouchPressed = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C);
#endif
			_isCrouched = crouchPressed;

			// Adjust collider height smoothly
			float targetHeight = _isCrouched ? CrouchingHeight : StandingHeight;
			float targetCenterY = targetHeight * 0.465f; // keep feet at ground level
			_controller.height = Mathf.Lerp(_controller.height, targetHeight, Time.deltaTime * 12f);
			_controller.center = new Vector3(0f, Mathf.Lerp(_controller.center.y, targetCenterY, Time.deltaTime * 12f), 0f);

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

		private void Move()
		{
			// set target speed based on crouch, sprint, or normal walk
			float targetSpeed = MoveSpeed;
			if (_isCrouched)
			{
				targetSpeed = CrouchSpeed;
			}
			else if (_input != null && _input.sprint)
			{
				targetSpeed = SprintSpeed;
			}

			if (_input == null || _input.move == Vector2.zero) targetSpeed = 0.0f;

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
			Vector2 moveInput = _input != null ? _input.move : Vector2.zero;
			Vector3 inputDirection = new Vector3(moveInput.x, 0.0f, moveInput.y).normalized;

			if (moveInput != Vector2.zero)
			{
				inputDirection = transform.right * moveInput.x + transform.forward * moveInput.y;
			}

			// move the player
			_controller.Move(inputDirection.normalized * (_speed * Time.deltaTime) + new Vector3(0.0f, _verticalVelocity, 0.0f) * Time.deltaTime);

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
				if (_input != null && _input.jump && _jumpTimeoutDelta <= 0.0f)
				{
					_verticalVelocity = Mathf.Sqrt(JumpHeight * -2f * Gravity);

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
