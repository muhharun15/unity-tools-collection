using UnityEngine;
namespace Simulation.Accumulator
{
    public class RotationManager : MonoBehaviour
    {
        public enum DragMode
        {
            Rotation,
            Position
        }

        [Header("Drag Settings")]
        public DragMode currentDragMode = DragMode.Rotation;
        public float rotationSpeed = 5f;

        [Header("Zoom Settings")]
        public float zoomSpeed = 1f;
        public float minZoom = 1f;
        public float maxZoom = 20f;

        private Vector3 originalRotation;
        private Vector3 originalPosition;
        private float originalZoom;

        private Vector3 offset;
        private float zDistance;

        private bool isPointerOverObject = false;

        void Start()
        {
            originalRotation = transform.eulerAngles;
            originalPosition = transform.position;
            originalZoom = transform.localScale.x;
        }

        void Update()
        {
            if (PanelInfoManager.isPanelInformationOpen) return;

            CheckPointerOverObject();

            if (isPointerOverObject)
            {
                HandleZoom();
            }
        }

        private void CheckPointerOverObject()
        {
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            RaycastHit hit;

            if (Physics.Raycast(ray, out hit))
            {
                // Cek apakah ray mengenai collider object ini
                isPointerOverObject = (hit.transform == transform);
            }
            else
            {
                isPointerOverObject = false;
            }
        }

        private void OnMouseDown()
        {
            if (PanelInfoManager.isPanelInformationOpen) return;
            
            if (currentDragMode == DragMode.Position)
            {
                zDistance = Camera.main.WorldToScreenPoint(transform.position).z;
                offset = transform.position - GetMouseWorldPos();
            }
        }

        private void OnMouseDrag()
        {
            if (PanelInfoManager.isPanelInformationOpen) return;

            if (currentDragMode == DragMode.Rotation)
            {
                float mouseX = Input.GetAxis("Mouse X");
                float mouseY = Input.GetAxis("Mouse Y");
                HandleRotationDrag(mouseX, mouseY);
            }
            else if (currentDragMode == DragMode.Position)
            {
                HandlePositionDrag();
            }
        }

        private void HandleRotationDrag(float mouseX, float mouseY)
        {
            float rotX = mouseX * rotationSpeed;
            float rotY = mouseY * rotationSpeed;

            transform.Rotate(Vector3.up, -rotX, Space.World);
            transform.Rotate(Vector3.right, rotY, Space.World);
        }

        private void HandlePositionDrag()
        {
            transform.position = GetMouseWorldPos() + offset;
        }

        private void HandleZoom()
        {
            float scroll = Input.GetAxis("Mouse ScrollWheel");

            if (scroll == 0f) return;

            float newScale = transform.localScale.x + scroll * zoomSpeed;
            newScale = Mathf.Clamp(newScale, minZoom, maxZoom);

            transform.localScale = Vector3.one * newScale;
        }

        private Vector3 GetMouseWorldPos()
        {
            Vector3 mousePoint = Input.mousePosition;
            mousePoint.z = zDistance;
            return Camera.main.ScreenToWorldPoint(mousePoint);
        }

        // ── Button Methods ──────────────────────────────────────────

        /// <summary>
        /// Set drag mode ke Rotation. Hubungkan ke Button OnClick().
        /// </summary>
        public void SetModeRotation()
        {
            currentDragMode = DragMode.Rotation;
            Debug.Log("Drag Mode: Rotation");
        }

        /// <summary>
        /// Set drag mode ke Position. Hubungkan ke Button OnClick().
        /// </summary>
        public void SetModePosition()
        {
            currentDragMode = DragMode.Position;
            Debug.Log("Drag Mode: Position");
        }

        /// <summary>
        /// Toggle antara Rotation dan Position. Hubungkan ke satu Toggle Button.
        /// </summary>
        public void ToggleDragMode()
        {
            currentDragMode = (currentDragMode == DragMode.Rotation)
                ? DragMode.Position
                : DragMode.Rotation;

            Debug.Log($"Drag Mode toggled to: {currentDragMode}");
        }

        /// <summary>
        /// Reset rotasi ke awal.
        /// </summary>
        public void ResetRotation()
        {
            transform.eulerAngles = originalRotation;
        }

        /// <summary>
        /// Reset posisi ke awal.
        /// </summary>
        public void ResetPosition()
        {
            transform.position = originalPosition;
        }

        /// <summary>
        /// Reset zoom ke awal.
        /// </summary>
        public void ResetZoom()
        {
            transform.localScale = Vector3.one * originalZoom;
        }

        /// <summary>
        /// Reset rotasi, posisi, dan zoom sekaligus.
        /// </summary>
        public void ResetAll()
        {
            ResetRotation();
            ResetPosition();
            ResetZoom();
        }
    }
}