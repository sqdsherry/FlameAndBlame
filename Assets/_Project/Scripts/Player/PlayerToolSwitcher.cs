using FlameAndBlame.Core;
using FlameAndBlame.Tools;
using UnityEngine;
using Zenject;

namespace FlameAndBlame.Player
{
    public class PlayerToolSwitcher : MonoBehaviour
    {
        [SerializeField] private HoseInteractor hoseInteractor;
        [SerializeField] private FireAxeTool fireAxeTool;

        private IInputReader _inputReader;
        private SignalBus _signalBus;

        public int ActiveSlot { get; private set; }

        [Inject]
        public void Construct(IInputReader inputReader, SignalBus signalBus)
        {
            _inputReader = inputReader;
            _signalBus = signalBus;
        }

        private void Awake()
        {
            if (hoseInteractor == null) hoseInteractor = GetComponent<HoseInteractor>();
            if (fireAxeTool == null) fireAxeTool = GetComponentInChildren<FireAxeTool>(true);
        }

        private void Start()
        {
            if (_inputReader != null)
            {
                _inputReader.OnSelectHosePressed += SelectHose;
                _inputReader.OnSelectAxePressed += SelectAxe;
            }

            EquipSlot(0);
        }

        private void OnDestroy()
        {
            if (_inputReader != null)
            {
                _inputReader.OnSelectHosePressed -= SelectHose;
                _inputReader.OnSelectAxePressed -= SelectAxe;
            }
        }

        public void ConfigureEditor(HoseInteractor hose, FireAxeTool axe)
        {
            hoseInteractor = hose;
            fireAxeTool = axe;
        }

        public void SelectHose()
        {
            EquipSlot(0);
        }

        public void SelectAxe()
        {
            EquipSlot(1);
        }

        public void EquipSlot(int slot)
        {
            ActiveSlot = slot == 1 ? 1 : 0;

            if (ActiveSlot == 0)
            {
                if (fireAxeTool != null)
                {
                    fireAxeTool.SetEquipped(false);
                }

                if (hoseInteractor != null && hoseInteractor.HeldNozzle != null)
                {
                    hoseInteractor.HeldNozzle.SetStowed(false);
                }

                _signalBus?.Fire(new ToolEquippedSignal(0, "Fire Hose"));
            }
            else
            {
                if (hoseInteractor != null && hoseInteractor.HeldNozzle != null)
                {
                    hoseInteractor.HeldNozzle.SetStowed(true);
                }

                if (fireAxeTool != null)
                {
                    fireAxeTool.SetEquipped(true);
                }

                _signalBus?.Fire(new ToolEquippedSignal(1, "Fire Axe"));
            }
        }
    }
}
